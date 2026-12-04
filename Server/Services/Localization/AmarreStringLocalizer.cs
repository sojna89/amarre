using Microsoft.Extensions.Localization;
using Remotely.Shared.Localization;

namespace Remotely.Server.Services.Localization;

/// <summary>
/// <see cref="IStringLocalizer"/> branché sur les fichiers <c>locales/*.json</c> (ICU MessageFormat).
/// Dans un composant : <c>@L["deploy.permanentAgents.title"]</c>, ou avec paramètres nommés :
/// <c>@L["devices.count", new { count }]</c>.
/// </summary>
public class AmarreStringLocalizer(MessageLocalizer _messages, ILanguageProvider _languageProvider) : IStringLocalizer
{
    public LocalizedString this[string name] => Get(name, null);

    public LocalizedString this[string name, params object[] arguments] =>
        Get(name, MessageLocalizer.FromPositionalArguments(arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        var language = _languageProvider.CurrentLanguage;
        IReadOnlyDictionary<string, string> messages;
        if (includeParentCultures)
        {
            messages = _messages.Catalog.GetMessages(language);
        }
        else if (_messages.Catalog.TryGetLocale(language, out var locale))
        {
            messages = locale.Messages;
        }
        else
        {
            yield break;
        }

        foreach (var (key, pattern) in messages)
        {
            yield return new LocalizedString(key, pattern, resourceNotFound: false);
        }
    }

    private LocalizedString Get(string name, object? args)
    {
        var found = _messages.TryFormat(_languageProvider.CurrentLanguage, name, args, out var value);
        return new LocalizedString(name, value, resourceNotFound: !found);
    }
}

public class AmarreStringLocalizerFactory(IStringLocalizer _localizer) : IStringLocalizerFactory
{
    // Un seul espace de clés pour toute l'application : le type ou la ressource demandés n'y changent rien.
    public IStringLocalizer Create(Type resourceSource) => _localizer;

    public IStringLocalizer Create(string baseName, string location) => _localizer;
}
