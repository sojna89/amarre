using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace Remotely.Shared.Localization;

/// <summary>
/// Un fichier de traduction <c>locales/&lt;code&gt;.json</c> : messages ICU à plat (« clé » : « message »)
/// et métadonnées sous <c>_meta</c>.
/// </summary>
public sealed class Locale(string code, string name, IReadOnlyDictionary<string, string> messages)
{
    public string Code { get; } = code;
    public string Name { get; } = name;
    public IReadOnlyDictionary<string, string> Messages { get; } = messages;
}

/// <summary>
/// Ensemble des langues disponibles, chargées depuis un ou plusieurs dossiers.
/// Le français est la langue de référence et le dernier recours : pt-BR → pt → fr → clé.
/// </summary>
public sealed class LocaleCatalog
{
    public const string ReferenceLanguage = "fr";
    public const string MetaKey = "_meta";

    private readonly Dictionary<string, Locale> _locales;
    private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _chains = new(StringComparer.OrdinalIgnoreCase);

    public LocaleCatalog(IEnumerable<Locale> locales)
    {
        _locales = new(StringComparer.OrdinalIgnoreCase);
        foreach (var locale in locales)
        {
            _locales[locale.Code] = _locales.TryGetValue(locale.Code, out var existing)
                ? Merge(existing, locale)
                : locale;
        }
    }

    public IReadOnlyCollection<Locale> Locales => _locales.Values;

    /// <summary>
    /// Charge tous les <c>*.json</c> des dossiers, dans l'ordre : un fichier d'un dossier suivant
    /// complète ou remplace, clé par clé, celui de même langue d'un dossier précédent.
    /// Un dossier absent est ignoré ; un fichier illisible est signalé à <paramref name="onError"/> puis ignoré.
    /// </summary>
    public static LocaleCatalog Load(IEnumerable<string> directories, Action<string, Exception>? onError = null)
    {
        var locales = new List<Locale>();
        foreach (var dir in directories)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal))
            {
                try
                {
                    locales.Add(Parse(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)));
                }
                catch (Exception ex)
                {
                    onError?.Invoke(file, ex);
                }
            }
        }
        return new LocaleCatalog(locales);
    }

    /// <summary>
    /// Lit un fichier de traduction. Les clés commençant par « _ » (dont <c>_meta</c>) ne sont pas des messages.
    /// </summary>
    /// <exception cref="FormatException">Le contenu n'est pas un objet JSON de chaînes.</exception>
    public static Locale Parse(string code, string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });

        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"{code}.json : un objet JSON est attendu.");
        }

        var name = code;
        var messages = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Name == MetaKey)
            {
                if (prop.Value.ValueKind == JsonValueKind.Object &&
                    prop.Value.TryGetProperty("name", out var metaName) &&
                    metaName.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(metaName.GetString()))
                {
                    name = metaName.GetString()!;
                }
                continue;
            }

            if (prop.Name.StartsWith('_'))
            {
                continue;
            }

            if (prop.Value.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"{code}.json : la valeur de « {prop.Name} » doit être une chaîne.");
            }

            messages[prop.Name] = prop.Value.GetString()!;
        }

        return new Locale(code, name, messages);
    }

    public bool TryGetLocale(string code, out Locale locale) => _locales.TryGetValue(code, out locale!);

    /// <summary>
    /// Langues consultées pour <paramref name="language"/>, de la plus précise au français :
    /// « pt-BR » → [pt-BR, pt, fr].
    /// </summary>
    public IReadOnlyList<string> GetFallbackChain(string? language)
    {
        return _chains.GetOrAdd(language ?? ReferenceLanguage, static lang =>
        {
            var chain = new List<string>();
            var current = lang.Trim();
            while (!string.IsNullOrEmpty(current))
            {
                if (!chain.Contains(current, StringComparer.OrdinalIgnoreCase))
                {
                    chain.Add(current);
                }
                var dash = current.LastIndexOf('-');
                current = dash > 0 ? current[..dash] : string.Empty;
            }
            if (!chain.Contains(ReferenceLanguage, StringComparer.OrdinalIgnoreCase))
            {
                chain.Add(ReferenceLanguage);
            }
            return chain;
        });
    }

    /// <summary>
    /// Cherche le message <paramref name="key"/> en suivant la chaîne de repli.
    /// <paramref name="foundIn"/> indique la langue qui l'a fourni (pour les règles de pluriel et la mise en forme).
    /// </summary>
    public bool TryGetMessage(string? language, string key, out string pattern, out string foundIn)
    {
        foreach (var code in GetFallbackChain(language))
        {
            if (_locales.TryGetValue(code, out var locale) &&
                locale.Messages.TryGetValue(key, out var value))
            {
                pattern = value;
                foundIn = locale.Code;
                return true;
            }
        }

        pattern = key;
        foundIn = language ?? ReferenceLanguage;
        return false;
    }

    /// <summary>
    /// Messages (non formatés) visibles dans <paramref name="language"/>, repli compris,
    /// éventuellement limités à un préfixe de clé (ex. « viewer. » pour la page du viewer).
    /// </summary>
    public IReadOnlyDictionary<string, string> GetMessages(string? language, string? keyPrefix = null)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var code in GetFallbackChain(language).Reverse())
        {
            if (!_locales.TryGetValue(code, out var locale))
            {
                continue;
            }
            foreach (var (key, value) in locale.Messages)
            {
                if (keyPrefix is null || key.StartsWith(keyPrefix, StringComparison.Ordinal))
                {
                    result[key] = value;
                }
            }
        }
        return result;
    }

    /// <summary>
    /// Culture .NET d'une langue (dates, nombres) ; culture invariante si le code est inconnu de .NET.
    /// </summary>
    public static CultureInfo GetCulture(string? language)
    {
        try
        {
            return string.IsNullOrWhiteSpace(language)
                ? CultureInfo.GetCultureInfo(ReferenceLanguage)
                : CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    private static Locale Merge(Locale existing, Locale overrides)
    {
        var messages = new Dictionary<string, string>(existing.Messages, StringComparer.Ordinal);
        foreach (var (key, value) in overrides.Messages)
        {
            messages[key] = value;
        }
        var name = overrides.Name != overrides.Code ? overrides.Name : existing.Name;
        return new Locale(existing.Code, name, messages);
    }
}
