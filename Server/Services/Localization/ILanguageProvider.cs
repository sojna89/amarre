using Remotely.Shared.Localization;
using System.Globalization;

namespace Remotely.Server.Services.Localization;

/// <summary>
/// Langue de l'interface, commune à tout le serveur (choisie par l'administrateur, pas par utilisateur).
/// </summary>
public interface ILanguageProvider
{
    string CurrentLanguage { get; }
    CultureInfo CurrentCulture { get; }
}

/// <summary>
/// Change la langue du serveur (enregistrement de « Configuration du serveur »).
/// </summary>
public interface ILanguageSettings
{
    void SetLanguage(string? language);
}

/// <summary>
/// Langue choisie dans « Configuration du serveur » (<see cref="Models.SettingsModel.Language"/>), gardée en mémoire :
/// lue au démarrage, mise à jour à chaque enregistrement des réglages. Français tant qu'aucune n'est choisie.
/// </summary>
public class ServerLanguageProvider : ILanguageProvider, ILanguageSettings
{
    private volatile Selection _current = new(LocaleCatalog.ReferenceLanguage);

    public string CurrentLanguage => _current.Language;

    public CultureInfo CurrentCulture => _current.Culture;

    public void SetLanguage(string? language)
    {
        var code = string.IsNullOrWhiteSpace(language) ? LocaleCatalog.ReferenceLanguage : language.Trim();
        if (!string.Equals(code, _current.Language, StringComparison.Ordinal))
        {
            _current = new Selection(code);
        }
    }

    private sealed class Selection(string language)
    {
        public string Language { get; } = language;
        public CultureInfo Culture { get; } = LocaleCatalog.GetCulture(language);
    }
}
