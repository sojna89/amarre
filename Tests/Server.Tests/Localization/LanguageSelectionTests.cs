using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Remotely.Server.Models;
using Remotely.Server.Services;
using Remotely.Server.Services.Localization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Remotely.Server.Tests.Localization;

/// <summary>
/// Langue choisie dans « Configuration du serveur ».
/// </summary>
[TestClass]
public class LanguageSelectionTests
{
    [TestMethod]
    public void Provider_FrenchByDefault_ThenSelectedLanguage()
    {
        var provider = new ServerLanguageProvider();
        Assert.AreEqual("fr", provider.CurrentLanguage);

        provider.SetLanguage(" pt-BR ");
        Assert.AreEqual("pt-BR", provider.CurrentLanguage);
        Assert.AreEqual("pt-BR", provider.CurrentCulture.Name);

        provider.SetLanguage(null);
        Assert.AreEqual("fr", provider.CurrentLanguage);
    }

    [TestMethod]
    public void Settings_WithoutLanguage_StayFrench()
    {
        // Réglages enregistrés avant l'ajout du choix de langue.
        var settings = JsonSerializer.Deserialize<SettingsModel>("""{ "MaxOrganizationCount": 1 }""")!;
        Assert.AreEqual("fr", settings.Language);
    }

    [TestMethod]
    public async Task SaveSettings_AppliesLanguage()
    {
        var dataService = IoCActivator.ServiceProvider.GetRequiredService<IDataService>();
        var language = IoCActivator.ServiceProvider.GetRequiredService<ILanguageProvider>();
        var settings = await dataService.GetSettings();
        var original = settings.Language;
        try
        {
            settings.Language = "en";
            await dataService.SaveSettings(settings);
            Assert.AreEqual("en", language.CurrentLanguage);
            Assert.AreEqual("en", (await dataService.GetSettings()).Language);
        }
        finally
        {
            settings.Language = original;
            await dataService.SaveSettings(settings);
        }
        Assert.AreEqual(original, language.CurrentLanguage);
    }

    [TestMethod]
    public void HtmlLang_FollowsLanguage()
    {
        var root = LocaleFilesTests.FindRepoRoot();
        StringAssert.Contains(File.ReadAllText(Path.Combine(root, "Server", "Components", "App.razor")), "<html lang=\"@LanguageProvider.CurrentLanguage\">");
        StringAssert.Contains(File.ReadAllText(Path.Combine(root, "Server", "Pages", "Viewer.cshtml")), "<html lang=\"@Model.Language\">");
    }
}
