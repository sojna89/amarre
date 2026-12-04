using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Remotely.Shared.Localization;

namespace Remotely.Desktop.Shared.Localization;

public interface IDesktopTranslationsLoader
{
    /// <summary>
    /// Demande au serveur <paramref name="host"/> sa langue et ses messages <c>desktop.*</c>, puis les applique.
    /// Sans réponse (serveur injoignable ou trop ancien), le texte reste en français.
    /// </summary>
    Task Load(string? host, CancellationToken cancellationToken = default);
}

public class DesktopTranslationsLoader(ILogger<DesktopTranslationsLoader> logger) : IDesktopTranslationsLoader
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private string? _loadedFrom;

    public async Task Load(string? host, CancellationToken cancellationToken = default)
    {
        var server = host?.Trim().TrimEnd('/');
        if (!Uri.TryCreate(server, UriKind.Absolute, out var serverUri) ||
            serverUri.Scheme != Uri.UriSchemeHttp && serverUri.Scheme != Uri.UriSchemeHttps ||
            string.Equals(server, _loadedFrom, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            using var httpClient = new HttpClient { Timeout = _timeout };
            var translations = await httpClient
                .GetFromJsonAsync<DesktopTranslations>($"{server}/api/localization/desktop", cancellationToken)
                .ConfigureAwait(false);

            if (translations is not null)
            {
                DesktopText.Apply(translations);
                _loadedFrom = server;
                logger.LogInformation("Langue du serveur : {Language}.", translations.Language);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Traductions du serveur indisponibles : textes en français.");
        }
    }
}
