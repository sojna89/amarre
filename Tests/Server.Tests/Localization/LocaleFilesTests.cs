using Jeffijoe.MessageFormat;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Remotely.Shared.Entities;
using Remotely.Shared.Enums;
using Remotely.Shared.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Remotely.Server.Tests.Localization;

/// <summary>
/// Contrôles des fichiers locales/*.json du dépôt et des clés utilisées dans le code.
/// </summary>
[TestClass]
public partial class LocaleFilesTests
{
    // Formats acceptés à l'identique par MessageFormat (.NET) et intl-messageformat (viewer).
    private static readonly Dictionary<string, HashSet<string?>> _portableStyles = new()
    {
        ["number"] = [null, "integer", "percent"],
        ["date"] = [null, "short", "full"],
        ["time"] = [null, "short", "full"],
    };

    private static readonly HashSet<string?> _allowedTypes = [null, "number", "date", "time", "plural", "select", "selectordinal"];

    private static readonly Lazy<string> _repoRoot = new(FindRepoRoot);

    private static string RepoRoot => _repoRoot.Value;

    private static string LocalesDir => Path.Combine(RepoRoot, "locales");

    [TestMethod]
    public void ReferenceFile_Exists()
    {
        Assert.IsTrue(File.Exists(Path.Combine(LocalesDir, $"{LocaleCatalog.ReferenceLanguage}.json")),
            "locales/fr.json est la référence de toutes les traductions.");
    }

    [TestMethod]
    public void EveryLocaleFile_IsValid_WithMetaName()
    {
        foreach (var file in Directory.EnumerateFiles(LocalesDir, "*.json"))
        {
            var code = Path.GetFileNameWithoutExtension(file);
            var locale = LocaleCatalog.Parse(code, File.ReadAllText(file));
            Assert.AreNotEqual(code, locale.Name, $"{code}.json : « _meta.name » (nom de la langue, affiché à l'administrateur) manquant.");
        }
    }

    [TestMethod]
    public void EveryMessage_IsValidIcu_WithPortableFormats()
    {
        var errors = new List<string>();
        foreach (var locale in LoadRepoLocales())
        {
            var formatter = new MessageFormatter(useCache: false, culture: LocaleCatalog.GetCulture(locale.Code));
            foreach (var (key, pattern) in locale.Messages)
            {
                try
                {
                    var args = IcuArguments.Parse(pattern);
                    foreach (var arg in args)
                    {
                        if (!_allowedTypes.Contains(arg.Type))
                        {
                            errors.Add($"{locale.Code} / {key} : type « {arg.Type} » non pris en charge.");
                        }
                        else if (arg.Type is not null && _portableStyles.TryGetValue(arg.Type, out var styles) && !styles.Contains(arg.Style))
                        {
                            errors.Add($"{locale.Code} / {key} : style « {arg.Type}, {arg.Style} » non portable (permis : {string.Join(", ", styles.Select(s => s ?? "(aucun)"))}).");
                        }
                    }
                    formatter.FormatMessage(pattern, SampleValues(args));
                }
                catch (Exception ex)
                {
                    errors.Add($"{locale.Code} / {key} : {ex.Message}");
                }
            }
        }
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    }

    [TestMethod]
    public void Translations_UseSameKeysAndArgumentsAsFrench()
    {
        var locales = LoadRepoLocales();
        var reference = locales.Single(l => l.Code == LocaleCatalog.ReferenceLanguage);
        var errors = new List<string>();

        foreach (var locale in locales.Where(l => l != reference))
        {
            foreach (var (key, pattern) in locale.Messages)
            {
                if (!reference.Messages.TryGetValue(key, out var frPattern))
                {
                    errors.Add($"{locale.Code} / {key} : clé absente de fr.json.");
                    continue;
                }
                var expected = ArgumentNames(frPattern);
                var actual = ArgumentNames(pattern);
                if (!expected.SetEquals(actual))
                {
                    errors.Add($"{locale.Code} / {key} : paramètres {{{string.Join(", ", actual.Order())}}}, attendus (fr) {{{string.Join(", ", expected.Order())}}}.");
                }
            }
        }
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    }

    [TestMethod]
    public void KeysUsedInCode_ExistInFrench()
    {
        var reference = LoadRepoLocales().Single(l => l.Code == LocaleCatalog.ReferenceLanguage);
        var used = FindKeysUsedInCode();

        // Garde-fou : si la recherche ne trouve plus rien, c'est elle qui est cassée.
        Assert.IsTrue(used.ContainsKey("deploy.permanentAgents.title"), "Recherche des clés dans le code à revoir.");

        var missing = used
            .Where(u => !reference.Messages.ContainsKey(u.Key))
            .Select(u => $"{u.Key} (utilisée dans {u.Value})")
            .ToList();
        Assert.IsEmpty(missing, "Clés absentes de locales/fr.json :" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [TestMethod]
    public void KeysUsedInViewer_StartWithViewerPrefix()
    {
        // Seules les clés « viewer.* » sont envoyées au navigateur : une autre clé s'y afficherait telle quelle.
        var wrong = FindKeysUsedInCode()
            .Where(u => u.Value.EndsWith(".ts", StringComparison.Ordinal) && !u.Key.StartsWith("viewer.", StringComparison.Ordinal))
            .Select(u => $"{u.Key} (utilisée dans {u.Value})")
            .ToList();
        Assert.IsEmpty(wrong, "Clés du viewer sans le préfixe « viewer. » :" + Environment.NewLine + string.Join(Environment.NewLine, wrong));
    }

    [TestMethod]
    public void KeysUsedInDesktop_StartWithDesktopPrefix()
    {
        // Seules les clés « desktop.* » sont embarquées et envoyées au client desktop.
        var used = FindKeysUsedInCode().Where(u => u.Value.StartsWith("Desktop.", StringComparison.Ordinal)).ToList();
        Assert.IsTrue(used.Any(u => u.Key == "desktop.main.viewers"), "Recherche des clés du client desktop à revoir.");
        var wrong = used
            .Where(u => !u.Key.StartsWith(DesktopTranslations.KeyPrefix, StringComparison.Ordinal))
            .Select(u => $"{u.Key} (utilisée dans {u.Value})")
            .ToList();
        Assert.IsEmpty(wrong, "Clés du client desktop sans le préfixe « desktop. » :" + Environment.NewLine + string.Join(Environment.NewLine, wrong));
    }

    [TestMethod]
    [DataRow(typeof(Device))]
    [DataRow(typeof(Remotely.Shared.Models.RemotelyUserOptions))]
    public void DisplayedModelProperties_HaveKeys(Type model)
    {
        // Noms de propriété affichés par L.DisplayName(…) (ex. tri des appareils) : clé model.<Type>.<Propriété>.
        var reference = LoadRepoLocales().Single(l => l.Code == LocaleCatalog.ReferenceLanguage);
        var missing = model.GetProperties()
            .Where(p => p.GetCustomAttribute<DisplayAttribute>() is not null)
            .Select(p => $"model.{model.Name}.{p.Name}")
            .Where(key => !reference.Messages.ContainsKey(key))
            .ToList();
        Assert.IsEmpty(missing, "Clés absentes de locales/fr.json :" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [TestMethod]
    [DataRow(typeof(RepeatInterval))]
    [DataRow(typeof(Theme))]
    [DataRow(typeof(PromptForAccessResult))]
    public void DisplayedEnums_HaveKeys(Type enumType)
    {
        // Valeurs affichées par L.EnumValue(…) : clé enum.<Type>.<Valeur>.
        var reference = LoadRepoLocales().Single(l => l.Code == LocaleCatalog.ReferenceLanguage);
        var missing = Enum.GetNames(enumType)
            .Select(name => $"enum.{enumType.Name}.{name}")
            .Where(key => !reference.Messages.ContainsKey(key))
            .ToList();
        Assert.IsEmpty(missing, "Clés absentes de locales/fr.json :" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [TestMethod]
    [DataRow("Server/Hubs")]
    [DataRow("Server/Services/DataService.cs")]
    public void ResultReasons_AreLocalized(string path)
    {
        // Raison d'échec affichée à l'utilisateur (toast, viewer, client desktop) : jamais un texte écrit en dur.
        var full = Path.Combine(RepoRoot, path);
        var files = Directory.Exists(full) ? Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories) : [full];
        var found = files
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(l => HardCodedReasonRegex().IsMatch(l.Text))
            .Select(l => $"{Path.GetRelativePath(RepoRoot, l.File)}:{l.Line}")
            .ToList();
        Assert.IsEmpty(found, "Raisons écrites en dur (utiliser _localizer[\"…\"]) :" + Environment.NewLine + string.Join(Environment.NewLine, found));
    }

    [GeneratedRegex("""(Result\.Fail(<[^>]*>)?|ShowMessage|ShowToast2?)\(\s*\$?"[^"]*[A-Za-zÀ-ÿ]{3,}""")]
    private static partial Regex HardCodedReasonRegex();

    [TestMethod]
    public void IcuArguments_ParsesNestedAndQuoted()
    {
        var args = IcuArguments.Parse("C'est l''agent '{'x'}' : {count, plural, =0 {aucun} one {# {name}} other {# appareils le {d, date, short}}} {g, select, other {{who}}}");
        CollectionAssert.AreEquivalent(
            new[] { "count", "name", "d", "g", "who" },
            args.Select(a => a.Name).ToArray());
        Assert.ThrowsExactly<FormatException>(() => IcuArguments.Parse("{count, plural, one {a}"));
        Assert.ThrowsExactly<FormatException>(() => IcuArguments.Parse("trop }"));
        Assert.ThrowsExactly<FormatException>(() => IcuArguments.Parse("{count, plural, one {# appareil}}"));
    }

    private static List<Locale> LoadRepoLocales()
    {
        return Directory.EnumerateFiles(LocalesDir, "*.json")
            .Select(f => LocaleCatalog.Parse(Path.GetFileNameWithoutExtension(f), File.ReadAllText(f)))
            .ToList();
    }

    private static HashSet<string> ArgumentNames(string pattern) =>
        IcuArguments.Parse(pattern).Select(a => a.Name).ToHashSet(StringComparer.Ordinal);

    private static Dictionary<string, object?> SampleValues(IEnumerable<IcuArguments.Argument> args)
    {
        var values = new Dictionary<string, object?>();
        foreach (var arg in args)
        {
            values[arg.Name] = arg.Type switch
            {
                "plural" or "selectordinal" or "number" => 1,
                "date" or "time" => new DateTime(2026, 12, 3, 14, 5, 0),
                _ => "other",
            };
        }
        return values;
    }

    // L["clé"], L["clé", …], L.Label("clé"), L.Html("clé"), localizer["clé"] (C#, Razor) et t("clé") (viewer TypeScript).
    [GeneratedRegex("""\b(?:L|_?[Ll]ocalizer)(?:\[|\.Label\(|\.Html\()\s*"([^"]+)"\s*[,\])]""")]
    private static partial Regex CSharpKeyRegex();

    // Clé dans un attribut : [Display(Name = "account.field.email")], [Compare(…, ErrorMessage = "account.validation.…")].
    [GeneratedRegex("""\b(?:Display\(Name|ErrorMessage)\s*=\s*"([a-z]\w*(?:\.\w+)+)"\s*[,)]""")]
    private static partial Regex AttributeKeyRegex();

    [GeneratedRegex("""\bt\(\s*["']([^"']+)["']""")]
    private static partial Regex TypeScriptKeyRegex();

    // Client desktop : DesktopText.Get("clé") (C#) et {l:T clé} (vues Avalonia).
    [GeneratedRegex("""(?:\bDesktopText\.(?:Get|Observe)\(\s*"([^"]+)"|\{l:T\s+([^}\s]+)\s*\})""")]
    private static partial Regex DesktopKeyRegex();

    private static Dictionary<string, string> FindKeysUsedInCode()
    {
        var used = new Dictionary<string, string>(StringComparer.Ordinal);
        var sources = new (string Dir, string[] Patterns, Regex Regex)[]
        {
            ("Server", ["*.razor", "*.cs", "*.cshtml"], CSharpKeyRegex()),
            ("Shared", ["*.cs"], CSharpKeyRegex()),
            (Path.Combine("Server", "wwwroot", "src"), ["*.ts"], TypeScriptKeyRegex()),
            ("Desktop.Shared", ["*.cs"], DesktopKeyRegex()),
            ("Desktop.UI", ["*.cs", "*.axaml"], DesktopKeyRegex()),
            ("Desktop.Win", ["*.cs"], DesktopKeyRegex()),
            ("Desktop.Linux", ["*.cs"], DesktopKeyRegex()),
        };

        foreach (var (dir, patterns, regex) in sources)
        {
            foreach (var pattern in patterns)
            {
                foreach (var file in Directory.EnumerateFiles(Path.Combine(RepoRoot, dir), pattern, SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(RepoRoot, file);
                    var parts = relative.Split(Path.DirectorySeparatorChar);
                    if (parts.Contains("bin") || parts.Contains("obj") || parts.Contains("lib") || file.EndsWith(".d.ts", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    foreach (var line in File.ReadLines(file))
                    {
                        // Les exemples en commentaire ne comptent pas.
                        var trimmed = line.TrimStart();
                        if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('*') || trimmed.StartsWith("/*", StringComparison.Ordinal))
                        {
                            continue;
                        }
                        var matches = regex.Matches(line).AsEnumerable();
                        if (regex == CSharpKeyRegex())
                        {
                            matches = matches.Concat(AttributeKeyRegex().Matches(line));
                        }
                        foreach (var match in matches)
                        {
                            // DesktopKeyRegex : la clé est dans le groupe 1 (C#) ou 2 (vue).
                            var key = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                            used.TryAdd(key, relative);
                        }
                    }
                }
            }
        }
        return used;
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Remotely.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Racine du dépôt (Remotely.sln) introuvable.");
    }
}
