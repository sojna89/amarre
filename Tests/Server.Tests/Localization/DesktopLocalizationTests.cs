using Microsoft.VisualStudio.TestTools.UnitTesting;
using Remotely.Server.API;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Localization;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Remotely.Server.Tests.Localization;

/// <summary>
/// Client desktop : textes des vues et des boîtes de dialogue, traductions envoyées par le serveur.
/// </summary>
[TestClass]
public partial class DesktopLocalizationTests
{
    private static readonly string[] DesktopProjects = ["Desktop.Shared", "Desktop.UI", "Desktop.Win", "Desktop.Linux"];

    [TestMethod]
    public void Views_HaveNoHardCodedText()
    {
        // Garde-fou des expressions.
        Assert.IsTrue(HardCodedContentRegex().IsMatch("<TextBlock Margin=\"5\">Spectateurs</TextBlock>"));
        Assert.IsTrue(HardCodedContentRegex().IsMatch("      Envois en cours :"));
        Assert.IsTrue(HardCodedAttributeRegex().IsMatch("<Button Content=\"Oui\" />"));
        Assert.IsFalse(HardCodedAttributeRegex().IsMatch("<Button Content=\"{l:T desktop.common.yes}\" />"));

        var problems = DesktopFiles("*.axaml")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(l => HardCodedAttributeRegex().IsMatch(l.Text) || HardCodedContentRegex().IsMatch(l.Text))
            .Select(l => $"{Path.GetRelativePath(LocaleFilesTests.FindRepoRoot(), l.File)}:{l.Line} : {l.Text.Trim()}")
            .ToList();
        Assert.IsEmpty(problems, "Texte écrit en dur ({l:T desktop.…}) :" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void Dialogs_HaveNoHardCodedText()
    {
        var problems = DesktopFiles("*.cs")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(l => HardCodedDialogRegex().IsMatch(l.Text))
            .Select(l => $"{Path.GetRelativePath(LocaleFilesTests.FindRepoRoot(), l.File)}:{l.Line} : {l.Text.Trim()}")
            .ToList();
        Assert.IsEmpty(problems, "Texte écrit en dur (DesktopText.Get(\"desktop.…\")) :" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void EmbeddedFrench_ResourceNameMatches()
    {
        // fr.json embarqué dans Desktop.Shared, lu par DesktopText sous ce nom.
        var root = LocaleFilesTests.FindRepoRoot();
        const string name = "Remotely.Desktop.Shared.locales.fr.json";
        StringAssert.Contains(File.ReadAllText(Path.Combine(root, "Desktop.Shared", "Desktop.Shared.csproj")), $"LogicalName=\"{name}\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(root, "Desktop.Shared", "Localization", "DesktopText.cs")), $"\"{name}\"");
    }

    [TestMethod]
    public void Controller_SendsServerLanguage_AndDesktopMessagesOnly()
    {
        var catalog = new LocaleCatalog(
        [
            LocaleCatalog.Parse("fr", """{ "desktop.a": "A fr", "desktop.b": "B fr", "viewer.c": "C" }"""),
            LocaleCatalog.Parse("en", """{ "desktop.a": "A en" }"""),
        ]);
        var translations = new LocalizationController(catalog, new FixedLanguage("en")).GetDesktop();

        Assert.AreEqual("en", translations.Language);
        Assert.AreEqual("A en", translations.Messages["desktop.a"]);
        // Repli sur le français pour une clé non traduite ; rien d'autre que desktop.*.
        Assert.AreEqual("B fr", translations.Messages["desktop.b"]);
        Assert.IsFalse(translations.Messages.ContainsKey("viewer.c"));
    }

    private static string[] DesktopFiles(string pattern)
    {
        var root = LocaleFilesTests.FindRepoRoot();
        return DesktopProjects
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(root, p), pattern, SearchOption.AllDirectories))
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "Fakes"))
            .ToArray();
    }

    private sealed class FixedLanguage(string language) : ILanguageProvider
    {
        public string CurrentLanguage => language;
        public CultureInfo CurrentCulture => CultureInfo.GetCultureInfo(language);
    }

    // Title="Session de chat", Content="Oui"… (une liaison ou {l:T …} commence par une accolade).
    [GeneratedRegex("""\b(?:Text|Title|Content|Header|ToolTip\.Tip|Watermark)="[^"{]*[A-Za-zÀ-ÿ]{2,}""")]
    private static partial Regex HardCodedAttributeRegex();

    // <TextBlock>Spectateurs</TextBlock>, ou texte seul sur sa ligne entre deux balises.
    [GeneratedRegex("""(?:>\s*[A-Za-zÀ-ÿ][^<>]*[A-Za-zÀ-ÿ]{2,}[^<>]*</|^\s*[A-Za-zÀ-ÿ][^<>="]*[A-Za-zÀ-ÿ]{2,}[^<>="]*$)""")]
    private static partial Regex HardCodedContentRegex();

    // _dialogProvider.Show("…"), DisplayMessage / SendMessageToViewer(…, "…").
    [GeneratedRegex("""(?:\.Show\(|SendMessageToViewer\([^,]+,)\s*\$?"[^"]*[A-Za-zÀ-ÿ]{3,}""")]
    private static partial Regex HardCodedDialogRegex();
}
