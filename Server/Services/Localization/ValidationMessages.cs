using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.Extensions.Localization;

namespace Remotely.Server.Services.Localization;

/// <summary>
/// Message d'erreur traduit d'un attribut de validation (<c>[Required]</c>, <c>[StringLength]</c>…).
/// </summary>
public static class ValidationMessages
{
    /// <summary>
    /// Dans l'ordre : <c>ErrorMessage</c> de l'attribut s'il s'agit d'une clé
    /// (<c>[Compare("Password", ErrorMessage = "account.validation.passwordMismatch")]</c>) ;
    /// sinon le message générique de l'attribut (<c>validation.required</c>, <c>validation.stringLength</c>…),
    /// sinon <paramref name="fallback"/> (message de .NET). Un texte écrit en dur dans <c>ErrorMessage</c> n'est pas affiché.
    /// Paramètres disponibles : <c>{field}</c> (nom affiché du champ), <c>{min}</c>, <c>{max}</c>, <c>{other}</c>.
    /// </summary>
    public static string Format(
        IStringLocalizer localizer,
        ValidationAttribute attribute,
        PropertyInfo property,
        string? fallback)
    {
        var args = new Dictionary<string, object?>
        {
            ["field"] = localizer.DisplayName(property),
        };

        switch (attribute)
        {
            case StringLengthAttribute stringLength:
                args["min"] = stringLength.MinimumLength;
                args["max"] = stringLength.MaximumLength;
                break;
            case MaxLengthAttribute maxLength:
                args["max"] = maxLength.Length;
                break;
            case MinLengthAttribute minLength:
                args["min"] = minLength.Length;
                break;
            case RangeAttribute range:
                args["min"] = range.Minimum;
                args["max"] = range.Maximum;
                break;
            case CompareAttribute compare:
                var other = property.DeclaringType?.GetProperty(compare.OtherProperty);
                args["other"] = other is null ? compare.OtherProperty : localizer.DisplayName(other);
                break;
        }

        // ErrorMessage n'est lu que s'il s'agit d'une clé : sans valeur fixée, .NET y renvoie
        // son propre message anglais ([EmailAddress], [Phone]…), indiscernable d'un texte écrit en dur.
        if (!string.IsNullOrEmpty(attribute.ErrorMessage))
        {
            var custom = localizer[attribute.ErrorMessage, args];
            if (!custom.ResourceNotFound)
            {
                return custom.Value;
            }
        }

        var key = GenericKey(attribute);
        if (key is not null)
        {
            var generic = localizer[key, args];
            if (!generic.ResourceNotFound)
            {
                return generic.Value;
            }
        }

        return fallback ?? attribute.FormatErrorMessage(args["field"]?.ToString() ?? property.Name);
    }

    /// <summary>Clé du message générique d'un attribut, ou <c>null</c> s'il n'en a pas.</summary>
    public static string? GenericKey(ValidationAttribute attribute) => attribute switch
    {
        RequiredAttribute => "validation.required",
        StringLengthAttribute { MinimumLength: > 0 } => "validation.stringLengthRange",
        StringLengthAttribute => "validation.stringLength",
        MaxLengthAttribute => "validation.maxLength",
        MinLengthAttribute => "validation.minLength",
        RangeAttribute => "validation.range",
        EmailAddressAttribute => "validation.email",
        PhoneAttribute => "validation.phone",
        UrlAttribute => "validation.url",
        CompareAttribute => "validation.compare",
        RegularExpressionAttribute => "validation.regularExpression",
        Models.PublicUrlAttribute => "validation.publicUrl",
        _ => null,
    };
}
