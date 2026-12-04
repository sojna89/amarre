using Microsoft.VisualStudio.TestTools.UnitTesting;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Entities;
using Remotely.Shared.Enums;
using Remotely.Shared.Localization;
using Remotely.Shared.Models;
using System;
using System.Globalization;

namespace Remotely.Server.Tests.Localization;

[TestClass]
public class LocalizerExtensionsTests
{
    private static readonly Microsoft.Extensions.Localization.IStringLocalizer L = RepoLocalizer.French;

    [TestMethod]
    public void DisplayName_UsesModelKey_ThenDisplayAttribute_ThenPropertyName()
    {
        Assert.AreEqual("Version de l'agent", L.DisplayName(typeof(Device).GetProperty(nameof(Device.AgentVersion))!));
        Assert.AreEqual("Votre nom", L.DisplayName(typeof(RemotelyUserOptions).GetProperty(nameof(RemotelyUserOptions.DisplayName))!));
        // Sans clé model.* : le [Display(Name = …)] de la propriété, traduit si c'est une clé.
        Assert.AreEqual("Display Name", L.DisplayName(typeof(Sample).GetProperty(nameof(Sample.Text))!));
        Assert.AreEqual("Nom du produit", L.DisplayName(typeof(Sample).GetProperty(nameof(Sample.Key))!));
        Assert.AreEqual(nameof(Device.ID), L.DisplayName(typeof(Device).GetProperty(nameof(Device.ID))!));
    }

    [TestMethod]
    public void EnumValue_UsesEnumKey_ThenValueName()
    {
        Assert.AreEqual("Tous les jours", L.EnumValue(RepeatInterval.Daily));
        // Sans clé enum.ScriptingShell.* : le nom de la valeur.
        Assert.AreEqual("PSCore", L.EnumValue(ScriptingShell.PSCore));
    }

    [TestMethod]
    public void Html_KeepsMessageMarkup_EncodesArguments()
    {
        var catalog = new LocaleCatalog([LocaleCatalog.Parse("fr", """{ "html": "<a href=\"/x\">Lien</a> {name}" }""")]);
        var localizer = new AmarreStringLocalizer(new MessageLocalizer(catalog), new FrenchOnly());
        Assert.AreEqual("<a href=\"/x\">Lien</a> &lt;script&gt;", localizer.Html("html", new { name = "<script>" }).Value);
    }

    private sealed class Sample
    {
        [System.ComponentModel.DataAnnotations.Display(Name = "Display Name")]
        public string? Text { get; set; }

        [System.ComponentModel.DataAnnotations.Display(Name = "branding.productName")]
        public string? Key { get; set; }
    }

    private sealed class FrenchOnly : ILanguageProvider
    {
        public string CurrentLanguage => "fr";
        public CultureInfo CurrentCulture => CultureInfo.GetCultureInfo("fr");
    }

    [TestMethod]
    public void QuotedBraces_ShownAsIs()
    {
        // '{…}' entre apostrophes : accolades affichées telles quelles (format de la clé API).
        StringAssert.Contains(L["apiKeys.help.header"].Value, "valeur \"{id-clé}:{secret}\" (deux-points");
    }

    [TestMethod]
    public void Label_AddsFrenchColon()
    {
        Assert.AreEqual("Alias :", L.Label("devices.field.alias"));
    }

    [TestMethod]
    [DataRow(512L, "512 o")]
    [DataRow(1_500L, "1.5 Ko")]
    [DataRow(2_000_000L, "2 Mo")]
    [DataRow(12_345_678_901L, "12.3 Go")]
    public void FileSize_SameAsBeforeTranslation(long bytes, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            // Culture du serveur dans l'image Docker (aucune variable LANG).
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.AreEqual(expected, L.FileSize(bytes));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void Plurals_FrenchCountsZeroAndOneAsSingular()
    {
        Assert.AreEqual("Suppression : 1 poste.", L["devices.toast.removed", new { count = 1 }].Value);
        Assert.AreEqual("Suppression : 3 postes.", L["devices.toast.removed", new { count = 3 }].Value);
        Assert.AreEqual("0 poste déplacé dans « Compta ».", L["devices.toast.moved", new { count = 0, group = "Compta" }].Value);
    }

    [TestMethod]
    public void Duration_UsesLargestUnit()
    {
        Assert.AreEqual("3 j", L.Duration(TimeSpan.FromDays(3.9)));
        Assert.AreEqual("5 h", L.Duration(TimeSpan.FromHours(5.5)));
        Assert.AreEqual("0 min", L.Duration(TimeSpan.FromSeconds(30)));
    }
}
