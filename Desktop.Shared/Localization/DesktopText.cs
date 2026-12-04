using System.Collections.Concurrent;
using System.ComponentModel;
using Remotely.Shared.Localization;

namespace Remotely.Desktop.Shared.Localization;

/// <summary>
/// Textes du client desktop (clés <c>desktop.*</c>). Avant toute connexion : le français de
/// <c>locales/fr.json</c>, embarqué dans l'exécutable. Dès que le serveur est joint
/// (<see cref="IDesktopTranslationsLoader"/>) : sa langue et ses messages, y compris ceux déposés
/// dans son dossier <c>AppData/locales</c>. Les fenêtres ouvertes se mettent à jour
/// (<c>{l:T desktop.…}</c> dans les vues).
/// </summary>
public static class DesktopText
{
    public const string EmbeddedFrenchResource = "Remotely.Desktop.Shared.locales.fr.json";

    private static readonly Locale _embeddedFrench = LoadEmbeddedFrench();
    private static readonly ConcurrentDictionary<string, LocalizedText> _observed = new(StringComparer.Ordinal);
    private static volatile State _state = new(
        LocaleCatalog.ReferenceLanguage,
        new MessageLocalizer(new LocaleCatalog([_embeddedFrench])));

    /// <summary>
    /// Exécute la mise à jour des fenêtres ouvertes (sur le thread d'interface, réglé par Desktop.UI).
    /// </summary>
    public static Action<Action> Dispatch { get; set; } = action => action();

    public static string Language => _state.Language;

    /// <summary>
    /// Message <paramref name="key"/> dans la langue courante : <c>DesktopText.Get("desktop.chat.header", new { organization })</c>.
    /// </summary>
    public static string Get(string key, object? args = null) => _state.Localizer.Format(_state.Language, key, args);

    /// <summary>
    /// Texte qui suit les changements de langue (lié par les vues).
    /// </summary>
    public static LocalizedText Observe(string key) => _observed.GetOrAdd(key, static k => new LocalizedText(k));

    /// <summary>
    /// Passe à la langue et aux messages reçus du serveur ; le français embarqué reste le dernier recours.
    /// </summary>
    public static void Apply(DesktopTranslations translations)
    {
        var language = string.IsNullOrWhiteSpace(translations.Language)
            ? LocaleCatalog.ReferenceLanguage
            : translations.Language.Trim();
        var received = new Locale(language, language, translations.Messages
            .Where(m => m.Key.StartsWith(DesktopTranslations.KeyPrefix, StringComparison.Ordinal))
            .ToDictionary(StringComparer.Ordinal));

        // Même code que le français embarqué : les messages reçus le complètent clé par clé.
        _state = new State(language, new MessageLocalizer(new LocaleCatalog([_embeddedFrench, received])));

        Dispatch(() =>
        {
            foreach (var text in _observed.Values)
            {
                text.Refresh();
            }
        });
    }

    private static Locale LoadEmbeddedFrench()
    {
        using var stream = typeof(DesktopText).Assembly.GetManifestResourceStream(EmbeddedFrenchResource);
        if (stream is null)
        {
            return new Locale(LocaleCatalog.ReferenceLanguage, LocaleCatalog.ReferenceLanguage, new Dictionary<string, string>());
        }

        using var reader = new StreamReader(stream);
        var all = LocaleCatalog.Parse(LocaleCatalog.ReferenceLanguage, reader.ReadToEnd());
        return new Locale(all.Code, all.Name, all.Messages
            .Where(m => m.Key.StartsWith(DesktopTranslations.KeyPrefix, StringComparison.Ordinal))
            .ToDictionary(StringComparer.Ordinal));
    }

    private sealed record State(string Language, MessageLocalizer Localizer);
}

/// <summary>
/// Message lié par une vue : <see cref="Value"/> change avec la langue.
/// </summary>
public sealed class LocalizedText : INotifyPropertyChanged
{
    internal LocalizedText(string key)
    {
        Key = key;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Key { get; }

    public string Value => DesktopText.Get(Key);

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
}
