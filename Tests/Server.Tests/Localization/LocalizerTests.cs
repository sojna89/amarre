using Microsoft.Extensions.Localization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Localization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Remotely.Server.Tests.Localization;

[TestClass]
public class LocalizerTests
{
    private static LocaleCatalog Catalog(params (string Code, string Json)[] files) =>
        new(files.Select(f => LocaleCatalog.Parse(f.Code, f.Json)));

    private static readonly LocaleCatalog _catalog = Catalog(
        ("fr", """
            {
              "_meta": { "name": "Français" },
              "hello": "Bonjour",
              "onlyFr": "Seulement en français",
              "devices": "{count, plural, =0 {aucun appareil} one {# appareil} other {# appareils}}",
              "greet": "Bonjour {name}, c'est l'agent",
              "pair": "{0} et {1}",
              "date": "Le {d, date, short}",
              "viewer.connect": "Connexion",
              "broken": "{count, plural, one {a}"
            }
            """),
        ("pt", """{ "_meta": { "name": "Português" }, "hello": "Olá", "onlyPt": "Só pt" }"""),
        ("pt-BR", """{ "_meta": { "name": "Português (Brasil)" }, "hello": "Oi" }"""),
        ("en", """{ "_meta": { "name": "English" }, "devices": "{count, plural, one {# device} other {# devices}}" }"""));

    [TestMethod]
    public void FallbackChain_GoesFromRegionToFrench()
    {
        CollectionAssert.AreEqual(new[] { "pt-BR", "pt", "fr" }, _catalog.GetFallbackChain("pt-BR").ToArray());
        CollectionAssert.AreEqual(new[] { "fr" }, _catalog.GetFallbackChain("fr").ToArray());
        CollectionAssert.AreEqual(new[] { "fr" }, _catalog.GetFallbackChain(null).ToArray());
    }

    [TestMethod]
    [DataRow("pt-BR", "hello", "Oi")]
    [DataRow("pt-BR", "onlyPt", "Só pt")]
    [DataRow("pt-BR", "onlyFr", "Seulement en français")]
    [DataRow("pt", "hello", "Olá")]
    [DataRow("de", "hello", "Bonjour")]
    [DataRow("fr", "inconnue", "inconnue")]
    public void Format_FollowsFallbackChain(string language, string key, string expected)
    {
        Assert.AreEqual(expected, new MessageLocalizer(_catalog).Format(language, key));
    }

    [TestMethod]
    [DataRow("fr", 0, "aucun appareil")]
    [DataRow("fr", 1, "1 appareil")]
    [DataRow("fr", 2, "2 appareils")]
    [DataRow("en", 1, "1 device")]
    [DataRow("en", 0, "0 devices")]
    public void Format_Plural_UsesRulesOfLanguage(string language, int count, string expected)
    {
        Assert.AreEqual(expected, new MessageLocalizer(_catalog).Format(language, "devices", new { count }));
    }

    [TestMethod]
    public void Format_NamedArguments_AndSingleApostrophes()
    {
        var localizer = new MessageLocalizer(_catalog);
        Assert.AreEqual("Bonjour Ana, c'est l'agent", localizer.Format("fr", "greet", new { name = "Ana" }));
        Assert.AreEqual("Bonjour Ana, c'est l'agent",
            localizer.Format("fr", "greet", new Dictionary<string, object?> { ["name"] = "Ana" }));
    }

    [TestMethod]
    public void Format_Date_UsesCultureOfLanguage()
    {
        Assert.AreEqual("Le 03/12/2026",
            new MessageLocalizer(_catalog).Format("fr", "date", new { d = new DateTime(2026, 12, 3) }));
    }

    [TestMethod]
    public void Format_WithoutLanguageCulture_KeepsServerFormats_ButFrenchPlurals()
    {
        var catalog = Catalog(("fr", """
            {
              "uploaded": "Déposé le : {date} UTC",
              "size": "{n} Go",
              "short": "{date, date, short}",
              "devices": "{count, plural, one {# appareil} other {# appareils}}"
            }
            """));
        var localizer = new MessageLocalizer(catalog, useLanguageCulture: false);
        var date = new DateTime(2026, 12, 3, 14, 5, 7);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            // Culture du serveur dans l'image Docker (aucune variable LANG).
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.AreEqual($"Déposé le : {date} UTC", localizer.Format("fr", "uploaded", new { date }));
            Assert.AreEqual("Déposé le : 12/03/2026 14:05:07 UTC", localizer.Format("fr", "uploaded", new { date }));
            Assert.AreEqual("12.5 Go", localizer.Format("fr", "size", new { n = 12.5 }));
            Assert.AreEqual("12/03/2026", localizer.Format("fr", "short", new { date }));
            // Pluriel français (0 → singulier), pas anglais.
            Assert.AreEqual("0 appareil", localizer.Format("fr", "devices", new { count = 0 }));

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.AreEqual("12,5 Go", localizer.Format("fr", "size", new { n = 12.5 }));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void Format_InvalidMessage_ReturnsPatternAndReportsError()
    {
        var errors = new List<string>();
        var localizer = new MessageLocalizer(_catalog, (lang, key, _) => errors.Add($"{lang}/{key}"));

        Assert.AreEqual("{count, plural, one {a}", localizer.Format("fr", "broken", new { count = 1 }));
        Assert.AreEqual("Bonjour {name}, c'est l'agent", localizer.Format("fr", "greet"));
        CollectionAssert.AreEqual(new[] { "fr/broken", "fr/greet" }, errors);
    }

    [TestMethod]
    public void StringLocalizer_PositionalAndNamedArguments()
    {
        var localizer = CreateStringLocalizer("fr");

        Assert.AreEqual("a et b", localizer["pair", "a", "b"].Value);
        Assert.AreEqual("2 appareils", localizer["devices", new { count = 2 }].Value);
        Assert.IsFalse(localizer["hello"].ResourceNotFound);

        var missing = localizer["absente"];
        Assert.IsTrue(missing.ResourceNotFound);
        Assert.AreEqual("absente", missing.Value);
    }

    [TestMethod]
    public void StringLocalizer_GetAllStrings_IncludesFallback()
    {
        var all = CreateStringLocalizer("pt-BR").GetAllStrings(true).ToDictionary(s => s.Name, s => s.Value);
        Assert.AreEqual("Oi", all["hello"]);
        Assert.AreEqual("Só pt", all["onlyPt"]);
        Assert.AreEqual("Seulement en français", all["onlyFr"]);

        var own = CreateStringLocalizer("pt-BR").GetAllStrings(false).Select(s => s.Name).ToArray();
        CollectionAssert.AreEqual(new[] { "hello" }, own);
    }

    [TestMethod]
    public void GetMessages_FiltersByPrefix()
    {
        var messages = _catalog.GetMessages("pt-BR", "viewer.");
        CollectionAssert.AreEqual(new[] { "viewer.connect" }, messages.Keys.ToArray());
    }

    [TestMethod]
    public void Load_LaterDirectoryOverridesKeys_AndAddsLanguages_AndSkipsInvalidFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "amarre-locales-" + Guid.NewGuid().ToString("N"));
        var builtIn = Directory.CreateDirectory(Path.Combine(root, "builtin")).FullName;
        var custom = Directory.CreateDirectory(Path.Combine(root, "custom")).FullName;
        try
        {
            File.WriteAllText(Path.Combine(builtIn, "fr.json"), """{ "_meta": { "name": "Français" }, "a": "A", "b": "B" }""");
            File.WriteAllText(Path.Combine(custom, "fr.json"), """{ "b": "B personnalisé" }""");
            File.WriteAllText(Path.Combine(custom, "es.json"), """{ "_meta": { "name": "Español" }, "a": "A es" }""");
            File.WriteAllText(Path.Combine(custom, "xx.json"), """{ "a": 12 }""");

            var errors = new List<string>();
            var catalog = LocaleCatalog.Load([builtIn, custom, Path.Combine(root, "absent")],
                (file, _) => errors.Add(Path.GetFileName(file)));
            var localizer = new MessageLocalizer(catalog);

            Assert.AreEqual("A", localizer.Format("fr", "a"));
            Assert.AreEqual("B personnalisé", localizer.Format("fr", "b"));
            Assert.AreEqual("A es", localizer.Format("es", "a"));
            Assert.AreEqual("B personnalisé", localizer.Format("es", "b"));
            Assert.IsTrue(catalog.TryGetLocale("fr", out var fr));
            Assert.AreEqual("Français", fr.Name);
            CollectionAssert.AreEqual(new[] { "xx.json" }, errors);
            Assert.IsFalse(catalog.TryGetLocale("xx", out _));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void GetCulture_UnknownCode_FallsBackToInvariant()
    {
        Assert.AreEqual("fr", LocaleCatalog.GetCulture("fr").Name);
        Assert.AreEqual(CultureInfo.InvariantCulture, LocaleCatalog.GetCulture("pas une culture !"));
    }

    private static IStringLocalizer CreateStringLocalizer(string language) =>
        new AmarreStringLocalizer(new MessageLocalizer(_catalog), new FixedLanguage(language));

    private sealed class FixedLanguage(string language) : ILanguageProvider
    {
        public string CurrentLanguage => language;
        public CultureInfo CurrentCulture => LocaleCatalog.GetCulture(language);
    }
}
