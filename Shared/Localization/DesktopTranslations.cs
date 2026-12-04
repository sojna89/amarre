namespace Remotely.Shared.Localization;

/// <summary>
/// Traductions envoyées au client desktop par <c>GET api/localization/desktop</c> :
/// langue du serveur et messages <c>desktop.*</c> de cette langue (repli compris).
/// </summary>
public sealed class DesktopTranslations
{
    public const string KeyPrefix = "desktop.";

    public string Language { get; set; } = LocaleCatalog.ReferenceLanguage;
    public Dictionary<string, string> Messages { get; set; } = [];
}
