using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Remotely.Server.Options;
using Remotely.Shared.Localization;

namespace Remotely.Server.Services.Localization;

public static class LocalizationSetup
{
    /// <summary>
    /// Dossier des traductions livrées avec le serveur (copiées depuis <c>locales/</c> à la compilation).
    /// </summary>
    public static string BuiltInLocalesDir => Path.Combine(AppContext.BaseDirectory, "locales");

    /// <summary>
    /// Dossier de traductions ajoutées sans recompiler (<c>/app/AppData/locales</c> dans l'image Docker) :
    /// une nouvelle langue, ou des clés qui remplacent celles livrées. Lu au démarrage.
    /// </summary>
    public static string GetCustomLocalesDir(IHostEnvironment env) =>
        Path.Combine(env.ContentRootPath, "AppData", "locales");

    public static IServiceCollection AddAmarreLocalization(this IServiceCollection services, IHostEnvironment env)
    {
        var directories = new[] { BuiltInLocalesDir, GetCustomLocalesDir(env) };

        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<LocaleCatalog>>();
            var catalog = LocaleCatalog.Load(directories,
                (file, ex) => logger.LogError(ex, "Fichier de traduction ignoré : {File}", file));

            if (!catalog.TryGetLocale(LocaleCatalog.ReferenceLanguage, out _))
            {
                logger.LogError("Traductions de référence ({Language}.json) introuvables dans {Directory} : l'interface affichera les clés.",
                    LocaleCatalog.ReferenceLanguage, BuiltInLocalesDir);
            }
            return catalog;
        });

        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<MessageLocalizer>>();
            var appOptions = sp.GetRequiredService<IOptions<ApplicationOptions>>().Value;
            return new MessageLocalizer(sp.GetRequiredService<LocaleCatalog>(),
                (language, key, ex) => logger.LogWarning(ex, "Message « {Key} » ({Language}) impossible à mettre en forme.", key, language),
                useLanguageCulture: appOptions.ApplyLanguageCulture);
        });

        services.AddSingleton<ServerLanguageProvider>();
        services.AddSingleton<ILanguageProvider>(sp => sp.GetRequiredService<ServerLanguageProvider>());
        services.AddSingleton<ILanguageSettings>(sp => sp.GetRequiredService<ServerLanguageProvider>());
        services.AddSingleton<IStringLocalizer, AmarreStringLocalizer>();
        services.AddSingleton<IStringLocalizerFactory, AmarreStringLocalizerFactory>();
        services.AddTransient(typeof(IStringLocalizer<>), typeof(StringLocalizer<>));
        return services;
    }

    /// <summary>
    /// Si <see cref="ApplicationOptions.ApplyLanguageCulture"/> est activé : applique la culture de la langue active
    /// (dates, nombres) à chaque requête, y compris aux circuits Blazor qu'elles ouvrent. Sinon, rien ne change :
    /// la culture reste celle du serveur.
    /// </summary>
    public static IApplicationBuilder UseAmarreCulture(this IApplicationBuilder app)
    {
        var appOptions = app.ApplicationServices.GetRequiredService<IOptions<ApplicationOptions>>().Value;
        if (!appOptions.ApplyLanguageCulture)
        {
            return app;
        }

        return app.Use(async (context, next) =>
        {
            var culture = context.RequestServices.GetRequiredService<ILanguageProvider>().CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = culture;
            System.Globalization.CultureInfo.CurrentUICulture = culture;
            await next();
        });
    }
}
