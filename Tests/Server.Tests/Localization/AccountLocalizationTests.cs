using Microsoft.AspNetCore.Identity;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Remotely.Server.Components;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Localization;
using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Remotely.Server.Tests.Localization;

/// <summary>
/// Pages de compte : messages de validation, erreurs d'Identity et messages d'état.
/// </summary>
[TestClass]
public class AccountLocalizationTests
{
    private static readonly Microsoft.Extensions.Localization.IStringLocalizer L = RepoLocalizer.French;

    [TestMethod]
    public void ErrorStatusMessages_StartWithErrorPrefix_InEveryLanguage()
    {
        // StatusMessage affiche en rouge les messages qui commencent par account.status.errorPrefix.
        var errors = Directory.EnumerateFiles(Path.Combine(LocaleFilesTests.FindRepoRoot(), "locales"), "*.json")
            .Select(f => LocaleCatalog.Parse(Path.GetFileNameWithoutExtension(f), File.ReadAllText(f)))
            .SelectMany(locale =>
            {
                var prefix = locale.Messages.TryGetValue("account.status.errorPrefix", out var p) ? p : null;
                return locale.Messages
                    .Where(m => m.Key.StartsWith("account.error.", StringComparison.Ordinal))
                    .Where(m => prefix is null || !m.Value.StartsWith(prefix, StringComparison.Ordinal))
                    .Select(m => $"{locale.Code} / {m.Key}");
            })
            .ToList();
        Assert.IsEmpty(errors, "Messages d'erreur sans le préfixe account.status.errorPrefix :" + Environment.NewLine + string.Join(Environment.NewLine, errors));
    }

    [TestMethod]
    public void Forms_UseLocalizedValidator()
    {
        var root = Path.Combine(LocaleFilesTests.FindRepoRoot(), "Server", "Components");
        var files = Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("<DataAnnotationsValidator", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(root, f))
            .ToList();
        Assert.IsEmpty(files, "Utiliser <LocalizedDataAnnotationsValidator /> (messages traduits) :" + Environment.NewLine + string.Join(Environment.NewLine, files));
    }

    [TestMethod]
    public void Validator_UsesGenericMessages_AndTranslatedDisplayNames()
    {
        var model = new SampleForm { Password = "abc", ConfirmPassword = "abd" };

        Assert.AreEqual("Ce champ est obligatoire.", Errors(model, nameof(SampleForm.Email)).Single());
        model.Email = "pas-une-adresse";
        Assert.AreEqual("Adresse e-mail invalide.", Errors(model, nameof(SampleForm.Email)).Single());
        Assert.AreEqual("Le champ Mot de passe doit comporter entre 6 et 100 caractères.", Errors(model, nameof(SampleForm.Password)).Single());
        Assert.AreEqual("Le mot de passe et sa confirmation ne correspondent pas.", Errors(model, nameof(SampleForm.ConfirmPassword)).Single());
        // Texte écrit en dur dans ErrorMessage : remplacé par le message générique traduit.
        Assert.AreEqual("Ce champ est obligatoire.", Errors(model, nameof(SampleForm.Code)).Single());

        model.Email = "a@b.fr";
        model.Password = model.ConfirmPassword = "abcdef";
        model.Code = "x";
        Assert.IsFalse(typeof(SampleForm).GetProperties().SelectMany(p => Errors(model, p.Name)).Any());
    }

    [TestMethod]
    public void Validator_EnglishMessage_WhenKeyMissing()
    {
        // Attribut sans message générique dans locales : message .NET.
        var english = LocalizedDataAnnotationsValidator.GetErrors(
            L, new Unknown(), typeof(Unknown).GetProperty(nameof(Unknown.Value))!, "x").Single();
        StringAssert.Contains(english, "Value");
    }

    [TestMethod]
    public void Validator_TranslatesCustomAttributes_AndModelFieldNames()
    {
        var url = LocalizedDataAnnotationsValidator.GetErrors(
            L, new UrlForm(), typeof(UrlForm).GetProperty(nameof(UrlForm.Url))!, "ftp://x").Single();
        Assert.AreEqual(L["validation.publicUrl"].Value, url);

        // Nom du champ : clé model.RemotelyUserOptions.*, et non le [Display] anglais du modèle partagé.
        var options = new Remotely.Shared.Models.RemotelyUserOptions { CommandModeShortcutBash = "/trop-long-pour-un-raccourci" };
        var property = typeof(Remotely.Shared.Models.RemotelyUserOptions).GetProperty(nameof(options.CommandModeShortcutBash))!;
        StringAssert.Contains(LocalizedDataAnnotationsValidator.GetErrors(L, options, property, options.CommandModeShortcutBash).Single(), "Raccourci Bash");
    }

    [TestMethod]
    public void IdentityErrors_AreTranslated()
    {
        var describer = new AmarreIdentityErrorDescriber(L);
        Assert.AreEqual("Le mot de passe doit comporter au moins 8 caractères.", describer.PasswordTooShort(8).Description);
        Assert.AreEqual("L'adresse e-mail « a@b.fr » est déjà utilisée.", describer.DuplicateEmail("a@b.fr").Description);
        Assert.AreEqual("PasswordTooShort", describer.PasswordTooShort(8).Code);
    }

    [TestMethod]
    public void IdentityErrorDescriber_OverridesEveryMessage_WithKey()
    {
        // Une nouvelle erreur ajoutée par .NET doit être traduite ici (sinon elle reste en anglais).
        var describer = new AmarreIdentityErrorDescriber(L);
        var english = new IdentityErrorDescriber();
        var problems = typeof(IdentityErrorDescriber)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.ReturnType == typeof(IdentityError) && m.IsVirtual)
            .Select(m =>
            {
                var args = m.GetParameters().Select(p => p.ParameterType == typeof(int) ? (object)3 : "x").ToArray();
                var translated = (IdentityError)m.Invoke(describer, args)!;
                var original = (IdentityError)m.Invoke(english, args)!;
                return translated.Description == original.Description ? m.Name : null;
            })
            .OfType<string>()
            .ToList();
        Assert.IsEmpty(problems, "Erreurs d'Identity non traduites (clé identity.<Code>) : " + string.Join(", ", problems));
    }

    [TestMethod]
    public void TwoFactor_RecoveryCodesLeft_Plural()
    {
        Assert.AreEqual("Il ne vous reste aucun code de récupération.", L["account.twoFactor.codesLeft", new { count = 0 }].Value);
        Assert.AreEqual("Il vous reste 1 code de récupération.", L["account.twoFactor.codesLeft", new { count = 1 }].Value);
        Assert.AreEqual("Il vous reste 3 codes de récupération.", L["account.twoFactor.codesLeft", new { count = 3 }].Value);
    }

    [TestMethod]
    public void QuotedArgument_KeepsApostrophes()
    {
        Assert.AreEqual("Erreur : impossible de charger l'utilisateur d'ID 'abc'.", L["account.error.userIdNotLoaded", new { userId = "abc" }].Value);
    }

    private static IEnumerable<string> Errors(object model, string property)
    {
        var info = model.GetType().GetProperty(property)!;
        return LocalizedDataAnnotationsValidator.GetErrors(L, model, info, info.GetValue(model));
    }

    private sealed class SampleForm
    {
        [Required]
        [EmailAddress]
        public string? Email { get; set; }

        [Required]
        [StringLength(100, MinimumLength = 6)]
        [Display(Name = "account.field.password")]
        public string? Password { get; set; }

        [Compare(nameof(Password), ErrorMessage = "account.validation.passwordMismatch")]
        public string? ConfirmPassword { get; set; }

        [Required(ErrorMessage = "Texte écrit en dur.")]
        public string? Code { get; set; }
    }

    private sealed class UrlForm
    {
        [Remotely.Server.Models.PublicUrl]
        public string? Url { get; set; }
    }

    private sealed class Unknown
    {
        [CreditCard]
        public string? Value { get; set; }
    }
}
