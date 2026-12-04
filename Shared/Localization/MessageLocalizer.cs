using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Jeffijoe.MessageFormat;

namespace Remotely.Shared.Localization;

/// <summary>
/// Met en forme les messages ICU MessageFormat (pluriel, select, paramètres nommés, dates et nombres)
/// d'un <see cref="LocaleCatalog"/>. Sans état propre à une langue : sûr en singleton.
/// </summary>
/// <param name="useLanguageCulture">
/// <c>true</c> : dates et nombres des messages mis en forme selon la langue (fr : 03/12/2026, 12,5).
/// <c>false</c> : selon la culture courante (<see cref="CultureInfo.CurrentCulture"/>), comme le reste de la page ;
/// les règles de pluriel restent celles de la langue dans les deux cas.
/// </param>
public sealed class MessageLocalizer(
    LocaleCatalog catalog,
    Action<string, string, Exception>? onFormatError = null,
    bool useLanguageCulture = true)
{
    private static readonly IReadOnlyDictionary<string, object?> _noArgs = new Dictionary<string, object?>();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> _propertyCache = new();

    // Une instance par langue (règles de pluriel, culture), et par culture courante si les formats en dépendent.
    // MessageFormatter n'étant pas garanti thread-safe, chaque instance est utilisée sous verrou.
    private readonly ConcurrentDictionary<string, MessageFormatter> _formatters = new(StringComparer.OrdinalIgnoreCase);

    public LocaleCatalog Catalog { get; } = catalog;

    /// <summary>
    /// Message <paramref name="key"/> dans <paramref name="language"/> (repli jusqu'au français),
    /// mis en forme avec <paramref name="args"/> : objet anonyme (<c>new { count }</c>),
    /// dictionnaire, ou <c>null</c>. La clé elle-même si elle n'existe dans aucune langue.
    /// </summary>
    public string Format(string? language, string key, object? args = null)
    {
        TryFormat(language, key, args, out var value);
        return value;
    }

    /// <returns><c>false</c> si la clé n'existe dans aucune langue (<paramref name="value"/> vaut alors la clé).</returns>
    public bool TryFormat(string? language, string key, object? args, out string value)
    {
        if (!Catalog.TryGetMessage(language, key, out var pattern, out var foundIn))
        {
            value = key;
            return false;
        }

        value = FormatPattern(foundIn, key, pattern, ToDictionary(args));
        return true;
    }

    /// <summary>
    /// Paramètres positionnels (<c>{0}</c>, <c>{1}</c>…) de l'interface <c>IStringLocalizer</c> ;
    /// un objet unique non primitif est pris comme paramètres nommés.
    /// </summary>
    public static object? FromPositionalArguments(object?[]? arguments)
    {
        if (arguments is null || arguments.Length == 0)
        {
            return null;
        }

        if (arguments.Length == 1 && arguments[0] is { } single && !IsScalar(single))
        {
            return single;
        }

        var dict = new Dictionary<string, object?>(arguments.Length);
        for (var i = 0; i < arguments.Length; i++)
        {
            dict[i.ToString(CultureInfo.InvariantCulture)] = arguments[i];
        }
        return dict;
    }

    private string FormatPattern(string language, string key, string pattern, IReadOnlyDictionary<string, object?> args)
    {
        var formatter = useLanguageCulture
            ? _formatters.GetOrAdd(language,
                static lang => new MessageFormatter(useCache: true, culture: LocaleCatalog.GetCulture(lang)))
            : _formatters.GetOrAdd($"{language}|{CultureInfo.CurrentCulture.Name}",
                _ => new MessageFormatter(useCache: true, culture: WithCurrentFormats(language)));
        try
        {
            lock (formatter)
            {
                return formatter.FormatMessage(pattern, args);
            }
        }
        catch (Exception ex)
        {
            // Un message mal formé ou un paramètre manquant ne doit pas casser la page : on affiche le message brut.
            onFormatError?.Invoke(language, key, ex);
            return pattern;
        }
    }

    /// <summary>
    /// Culture de la langue (règles de pluriel) avec les formats de dates et de nombres de la culture courante.
    /// </summary>
    private static CultureInfo WithCurrentFormats(string language)
    {
        var culture = (CultureInfo)LocaleCatalog.GetCulture(language).Clone();
        culture.DateTimeFormat = CultureInfo.CurrentCulture.DateTimeFormat;
        culture.NumberFormat = CultureInfo.CurrentCulture.NumberFormat;
        return CultureInfo.ReadOnly(culture);
    }

    private static IReadOnlyDictionary<string, object?> ToDictionary(object? args)
    {
        switch (args)
        {
            case null:
                return _noArgs;
            case IReadOnlyDictionary<string, object?> readOnly:
                return readOnly;
            case IDictionary<string, object?> dict:
                return new Dictionary<string, object?>(dict);
            case IDictionary legacy:
                {
                    var result = new Dictionary<string, object?>();
                    foreach (DictionaryEntry entry in legacy)
                    {
                        result[Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty] = entry.Value;
                    }
                    return result;
                }
            default:
                {
                    var props = _propertyCache.GetOrAdd(args.GetType(),
                        static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                            .ToArray());
                    var result = new Dictionary<string, object?>(props.Length);
                    foreach (var prop in props)
                    {
                        result[prop.Name] = prop.GetValue(args);
                    }
                    return result;
                }
        }
    }

    private static bool IsScalar(object value) =>
        value is string or DateTime or DateTimeOffset or TimeSpan or Guid or Enum ||
        value.GetType().IsPrimitive ||
        value is decimal;
}
