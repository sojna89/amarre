namespace Remotely.Server.Options;

public class ApplicationOptions
{
    public const string SectionKey = "ApplicationOptions";
    public string DbProvider { get; set; } = "SQLite";
    public string? DockerGatewayIp { get; set; }
    // Dossier où persister les clés DataProtection. Fixé par l'image Docker sur un volume, pour que les clés
    // survivent au passage en utilisateur non-root (le dossier par défaut dépend du HOME). Vide = défaut ASP.NET.
    public string? DataProtectionKeyDir { get; set; }
    // Dates et nombres mis en forme selon la langue de l'interface (fr : 03/12/2026, 12,5). Désactivé par défaut :
    // ils restent dans la culture du serveur, comme avant les traductions (invariante dans l'image Docker : 12/03/2026, 12.5).
    // Variable d'environnement : Remotely_ApplicationOptions__ApplyLanguageCulture=true
    public bool ApplyLanguageCulture { get; set; }
}
