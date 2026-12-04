using Remotely.Server.Filters;
using Remotely.Server.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Remotely.Server.Services;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Localization;
using System.Text.Json;

namespace Remotely.Server.Pages;

[ServiceFilter(typeof(ViewerAuthorizationFilter))]
public class ViewerModel(
    IDataService _dataService,
    LocaleCatalog _locales,
    ILanguageProvider _languageProvider,
    IStringLocalizer _localizer) : PageModel
{
    public string FaviconUrl { get; } = "favicon.ico";
    public string Language => _languageProvider.CurrentLanguage;
    public string LogoUrl { get; set; } = string.Empty;
    public string PageDescription => _localizer["viewer.page.description"];
    public string PageTitle => _localizer["viewer.page.title"];
    public string ThemeUrl { get; private set; } = string.Empty;
    public string UserDisplayName { get; private set; } = string.Empty;

    /// <summary>
    /// Traductions du viewer (clés « viewer. ») pour src/I18n.ts. Sérialisées avec l'encodeur par défaut,
    /// qui échappe « &lt; » et « &gt; » : sans risque dans une balise script.
    /// </summary>
    public string I18nJson => JsonSerializer.Serialize(new
    {
        lang = _languageProvider.CurrentLanguage,
        messages = _locales.GetMessages(_languageProvider.CurrentLanguage, "viewer.")
    });

    public async Task OnGet()
    {
        var theme = await GetTheme();

        ThemeUrl = theme switch
        {
            ViewerPageTheme.Dark => "/css/remote-control-dark.css",
            ViewerPageTheme.Light => "/css/remote-control-light.css",
            _ => "/css/remote-control-dark.css"
        };
        UserDisplayName = await GetUserDisplayName();
        LogoUrl = await GetLogoUrl();
    }

    private async Task<string> GetLogoUrl()
    {
        return await GetTheme() == ViewerPageTheme.Dark ?
           "/images/viewer/remotely-logo-dark.svg" :
           "/images/viewer/remotely-logo-light.svg";
    }

    private Task<ViewerPageTheme> GetTheme()
    {
        // TODO: Implement light theme in new viewer design.
        return Task.FromResult(ViewerPageTheme.Dark);
        //if (User.Identity.IsAuthenticated)
        //{
        //    var user = _dataService.GetUserByNameWithOrg(User.Identity.Name);

        //    var userTheme = user.UserOptions.Theme switch
        //    {
        //        Theme.Light => ViewerPageTheme.Light,
        //        Theme.Dark => ViewerPageTheme.Dark,
        //        _ => ViewerPageTheme.Dark
        //    };
        //    return Task.FromResult(userTheme);
        //}

        //var appTheme = _appConfig.Theme switch
        //{
        //    Theme.Light => ViewerPageTheme.Light,
        //    Theme.Dark => ViewerPageTheme.Dark,
        //    _ => ViewerPageTheme.Dark
        //};
        //return Task.FromResult(appTheme);
    }

    private async Task<string> GetUserDisplayName()
    {
        if (string.IsNullOrWhiteSpace(User?.Identity?.Name))
        {
            return string.Empty;
        }

        var userResult = await _dataService.GetUserByName(User.Identity.Name);

        if (!userResult.IsSuccess)
        {
            return string.Empty;
        }

        var user = userResult.Value;
        var displayName = user.UserOptions?.DisplayName ?? user.UserName ?? string.Empty;
        return displayName;
    }
}
