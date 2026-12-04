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
/// Pour l'instant toujours le français. Le choix dans « Configuration du serveur » viendra avec
/// l'ajout des autres langues.
/// </summary>
public class DefaultLanguageProvider : ILanguageProvider
{
    private static readonly CultureInfo _culture = LocaleCatalog.GetCulture(LocaleCatalog.ReferenceLanguage);

    public string CurrentLanguage => LocaleCatalog.ReferenceLanguage;

    public CultureInfo CurrentCulture => _culture;
}
