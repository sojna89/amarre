using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Remotely.Server.Services.Localization;

/// <summary>
/// Textes construits à partir de plusieurs messages ou d'une valeur (propriété, taille, durée).
/// </summary>
public static class LocalizerExtensions
{
    /// <summary>
    /// Nom affiché d'une propriété : clé <c>model.&lt;Type&gt;.&lt;Propriété&gt;</c> (ex. <c>model.Device.AgentVersion</c>),
    /// à défaut le <c>[Display(Name = …)]</c> de la propriété, traduit si c'est une clé
    /// (<c>[Display(Name = "account.field.password")]</c>), à défaut le nom de la propriété.
    /// </summary>
    public static string DisplayName(this IStringLocalizer localizer, PropertyInfo property)
    {
        var text = localizer[$"model.{property.DeclaringType?.Name}.{property.Name}"];
        if (!text.ResourceNotFound)
        {
            return text.Value;
        }

        var name = property.GetCustomAttribute<DisplayAttribute>()?.Name;
        if (name is null)
        {
            return property.Name;
        }

        var fromKey = localizer[name];
        return fromKey.ResourceNotFound ? name : fromKey.Value;
    }

    /// <summary>
    /// Valeur d'énumération affichée : clé <c>enum.&lt;Type&gt;.&lt;Valeur&gt;</c> (ex. <c>enum.RepeatInterval.Daily</c>),
    /// à défaut le nom de la valeur.
    /// </summary>
    public static string EnumValue<TEnum>(this IStringLocalizer localizer, TEnum value) where TEnum : struct, Enum
    {
        var text = localizer[$"enum.{typeof(TEnum).Name}.{value}"];
        return text.ResourceNotFound ? value.ToString() : text.Value;
    }

    /// <summary>
    /// Message contenant du HTML (lien, <c>&lt;strong&gt;</c>…) rendu tel quel : <c>@L.Html("downloads.deployHint")</c>.
    /// Le message vient des fichiers de traduction (livrés ou déposés par l'administrateur du serveur) ;
    /// les paramètres, eux, sont encodés en HTML.
    /// </summary>
    public static MarkupString Html(this IStringLocalizer localizer, string key, object? args = null)
    {
        if (args is null)
        {
            return new MarkupString(localizer[key].Value);
        }

        var encoded = new Dictionary<string, object?>();
        foreach (var property in args.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var value = property.GetValue(args);
            encoded[property.Name] = value is string text ? HtmlEncoder.Default.Encode(text) : value;
        }
        return new MarkupString(localizer[key, encoded].Value);
    }

    /// <summary>
    /// Libellé suivi de deux-points, selon l'usage de la langue (fr : « Alias : », en : « Alias: »).
    /// </summary>
    public static string Label(this IStringLocalizer localizer, string key) =>
        localizer["common.label", new { label = localizer[key].Value }].Value;

    /// <summary>
    /// Taille de fichier en unités décimales (o, Ko, Mo, Go), une décimale au plus.
    /// </summary>
    public static string FileSize(this IStringLocalizer localizer, long bytes)
    {
        var (key, value) = bytes switch
        {
            >= 1_000_000_000 => ("common.size.gigabytes", bytes / 1_000_000_000.0),
            >= 1_000_000 => ("common.size.megabytes", bytes / 1_000_000.0),
            >= 1_000 => ("common.size.kilobytes", bytes / 1_000.0),
            _ => ("common.size.bytes", bytes),
        };
        // Nombre mis en forme ici (culture courante) : le message ne fait que placer l'unité.
        return localizer[key, new { size = value.ToString("0.#", CultureInfo.CurrentCulture) }].Value;
    }

    /// <summary>
    /// Durée arrondie à l'unité la plus grande : jours, heures ou minutes (« 3 j », « 5 h », « 30 min »).
    /// </summary>
    public static string Duration(this IStringLocalizer localizer, TimeSpan duration) => duration switch
    {
        { TotalDays: >= 1 } => localizer["common.duration.days", new { count = (int)duration.TotalDays }].Value,
        { TotalHours: >= 1 } => localizer["common.duration.hours", new { count = (int)duration.TotalHours }].Value,
        _ => localizer["common.duration.minutes", new { count = (int)duration.TotalMinutes }].Value,
    };
}
