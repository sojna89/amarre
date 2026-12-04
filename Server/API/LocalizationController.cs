using Microsoft.AspNetCore.Mvc;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Localization;

namespace Remotely.Server.API;

/// <summary>
/// Traductions du client desktop, demandées à son démarrage (sans authentification, comme le branding) :
/// le client affiche ainsi la langue du serveur, traductions déposées dans <c>AppData/locales</c> comprises.
/// </summary>
[Route("api/[controller]")]
[ApiController]
public class LocalizationController(LocaleCatalog locales, ILanguageProvider languageProvider) : ControllerBase
{
    [HttpGet("desktop")]
    public DesktopTranslations GetDesktop()
    {
        var language = languageProvider.CurrentLanguage;
        return new DesktopTranslations
        {
            Language = language,
            Messages = new(locales.GetMessages(language, DesktopTranslations.KeyPrefix)),
        };
    }
}
