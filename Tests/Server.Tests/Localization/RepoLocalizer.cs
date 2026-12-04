using Microsoft.Extensions.Localization;
using Remotely.Server.Services.Localization;
using Remotely.Shared.Localization;
using System;
using System.Globalization;
using System.IO;

namespace Remotely.Server.Tests.Localization;

/// <summary>
/// Localizer branché sur les vrais fichiers locales/*.json du dépôt, pour tester un texte affiché.
/// </summary>
internal static class RepoLocalizer
{
    private static readonly Lazy<MessageLocalizer> _messages = new(() =>
        new MessageLocalizer(LocaleCatalog.Load([Path.Combine(LocaleFilesTests.FindRepoRoot(), "locales")])));

    public static IStringLocalizer French { get; } = For(LocaleCatalog.ReferenceLanguage);

    public static IStringLocalizer For(string language) =>
        new AmarreStringLocalizer(_messages.Value, new FixedLanguage(language));

    private sealed class FixedLanguage(string language) : ILanguageProvider
    {
        public string CurrentLanguage => language;
        public CultureInfo CurrentCulture => LocaleCatalog.GetCulture(language);
    }
}
