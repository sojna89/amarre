using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace Remotely.Server.Services.Localization;

/// <summary>
/// Erreurs d'Identity (mot de passe trop court, adresse déjà utilisée…) lues dans locales/*.json :
/// clé <c>identity.&lt;Code&gt;</c> (ex. <c>identity.PasswordTooShort</c>), à défaut le message anglais d'origine.
/// </summary>
public sealed class AmarreIdentityErrorDescriber(IStringLocalizer localizer) : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Localize(base.DefaultError());
    public override IdentityError ConcurrencyFailure() => Localize(base.ConcurrencyFailure());
    public override IdentityError PasswordMismatch() => Localize(base.PasswordMismatch());
    public override IdentityError InvalidToken() => Localize(base.InvalidToken());
    public override IdentityError RecoveryCodeRedemptionFailed() => Localize(base.RecoveryCodeRedemptionFailed());
    public override IdentityError LoginAlreadyAssociated() => Localize(base.LoginAlreadyAssociated());
    public override IdentityError InvalidUserName(string? userName) => Localize(base.InvalidUserName(userName), new { userName });
    public override IdentityError InvalidEmail(string? email) => Localize(base.InvalidEmail(email), new { email });
    public override IdentityError DuplicateUserName(string userName) => Localize(base.DuplicateUserName(userName), new { userName });
    public override IdentityError DuplicateEmail(string email) => Localize(base.DuplicateEmail(email), new { email });
    public override IdentityError InvalidRoleName(string? role) => Localize(base.InvalidRoleName(role), new { role });
    public override IdentityError DuplicateRoleName(string role) => Localize(base.DuplicateRoleName(role), new { role });
    public override IdentityError UserAlreadyHasPassword() => Localize(base.UserAlreadyHasPassword());
    public override IdentityError UserLockoutNotEnabled() => Localize(base.UserLockoutNotEnabled());
    public override IdentityError UserAlreadyInRole(string role) => Localize(base.UserAlreadyInRole(role), new { role });
    public override IdentityError UserNotInRole(string role) => Localize(base.UserNotInRole(role), new { role });
    public override IdentityError PasswordTooShort(int length) => Localize(base.PasswordTooShort(length), new { length });
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Localize(base.PasswordRequiresUniqueChars(uniqueChars), new { uniqueChars });
    public override IdentityError PasswordRequiresNonAlphanumeric() => Localize(base.PasswordRequiresNonAlphanumeric());
    public override IdentityError PasswordRequiresDigit() => Localize(base.PasswordRequiresDigit());
    public override IdentityError PasswordRequiresLower() => Localize(base.PasswordRequiresLower());
    public override IdentityError PasswordRequiresUpper() => Localize(base.PasswordRequiresUpper());

    private IdentityError Localize(IdentityError error, object? args = null)
    {
        var text = args is null ? localizer[$"identity.{error.Code}"] : localizer[$"identity.{error.Code}", args];
        if (!text.ResourceNotFound)
        {
            error.Description = text.Value;
        }
        return error;
    }
}
