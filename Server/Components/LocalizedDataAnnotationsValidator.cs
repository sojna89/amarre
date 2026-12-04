using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using Remotely.Server.Services.Localization;

namespace Remotely.Server.Components;

/// <summary>
/// Remplace <see cref="DataAnnotationsValidator"/> : mêmes règles (<c>[Required]</c>, <c>[StringLength]</c>…),
/// messages lus dans locales/*.json (voir <see cref="ValidationMessages"/>) au lieu des messages anglais de .NET.
/// Valide les propriétés du modèle du formulaire (pas les objets imbriqués, comme le validateur d'origine).
/// </summary>
public sealed class LocalizedDataAnnotationsValidator : ComponentBase, IDisposable
{
    private EditContext? _editContext;
    private ValidationMessageStore? _messages;

    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    [Inject]
    private IStringLocalizer Localizer { get; set; } = null!;

    public void Dispose() => Detach();

    protected override void OnParametersSet()
    {
        if (CurrentEditContext is null)
        {
            throw new InvalidOperationException(
                $"{nameof(LocalizedDataAnnotationsValidator)} doit être placé dans un EditForm.");
        }

        if (ReferenceEquals(CurrentEditContext, _editContext))
        {
            return;
        }

        Detach();
        _editContext = CurrentEditContext;
        _messages = new ValidationMessageStore(_editContext);
        _editContext.OnValidationRequested += OnValidationRequested;
        _editContext.OnFieldChanged += OnFieldChanged;
    }

    private void Detach()
    {
        if (_editContext is null)
        {
            return;
        }
        _editContext.OnValidationRequested -= OnValidationRequested;
        _editContext.OnFieldChanged -= OnFieldChanged;
        _messages?.Clear();
        _editContext = null;
    }

    private void OnValidationRequested(object? sender, ValidationRequestedEventArgs e)
    {
        if (_editContext is null || _messages is null)
        {
            return;
        }

        _messages.Clear();
        var model = _editContext.Model;
        foreach (var property in model.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            Validate(new FieldIdentifier(model, property.Name), property);
        }
        _editContext.NotifyValidationStateChanged();
    }

    private void OnFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        if (_editContext is null || _messages is null)
        {
            return;
        }

        var property = e.FieldIdentifier.Model.GetType().GetProperty(e.FieldIdentifier.FieldName);
        _messages.Clear(e.FieldIdentifier);
        if (property is not null)
        {
            Validate(e.FieldIdentifier, property);
        }
        _editContext.NotifyValidationStateChanged();
    }

    private void Validate(FieldIdentifier field, PropertyInfo property)
    {
        if (property.GetIndexParameters().Length > 0 || !property.CanRead)
        {
            return;
        }

        var value = property.GetValue(field.Model);
        foreach (var error in GetErrors(Localizer, field.Model, property, value))
        {
            _messages!.Add(field, error);
        }
    }

    /// <summary>
    /// Erreurs traduites d'une propriété. Comme <see cref="Validator"/> : si <c>[Required]</c> échoue,
    /// les autres attributs ne sont pas vérifiés.
    /// </summary>
    public static IEnumerable<string> GetErrors(IStringLocalizer localizer, object model, PropertyInfo property, object? value)
    {
        var attributes = property.GetCustomAttributes<ValidationAttribute>(inherit: true)
            .OrderBy(a => a is RequiredAttribute ? 0 : 1)
            .ToList();
        if (attributes.Count == 0)
        {
            yield break;
        }

        var context = new ValidationContext(model)
        {
            MemberName = property.Name,
            DisplayName = localizer.DisplayName(property),
        };

        foreach (var attribute in attributes)
        {
            var result = attribute.GetValidationResult(value, context);
            if (result == ValidationResult.Success)
            {
                continue;
            }

            yield return ValidationMessages.Format(localizer, attribute, property, result?.ErrorMessage);
            if (attribute is RequiredAttribute)
            {
                yield break;
            }
        }
    }
}
