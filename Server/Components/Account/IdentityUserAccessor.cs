using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Remotely.Shared.Entities;

namespace Remotely.Server.Components.Account;

internal sealed class IdentityUserAccessor(
    UserManager<RemotelyUser> userManager,
    IdentityRedirectManager redirectManager,
    IStringLocalizer localizer)
{
    public async Task<RemotelyUser> GetRequiredUserAsync(HttpContext context)
    {
        var user = await userManager.GetUserAsync(context.User);

        if (user is null)
        {
            redirectManager.RedirectToWithStatus("Account/InvalidUser", localizer["account.error.userIdNotLoaded", new { userId = userManager.GetUserId(context.User) }], context);
        }

        return user;
    }
}
