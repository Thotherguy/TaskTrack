using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace TaskTrack.Data;

// Include failed password checks from the built-in Identity login page.
public sealed class AccountSignInManager(UserManager<IdentityUser> users,
    IHttpContextAccessor context, IUserClaimsPrincipalFactory<IdentityUser> claims,
    IOptions<IdentityOptions> options, ILogger<SignInManager<IdentityUser>> logger,
    IAuthenticationSchemeProvider schemes, IUserConfirmation<IdentityUser> confirmation)
    : SignInManager<IdentityUser>(users, context, claims, options, logger, schemes, confirmation)
{
    public override Task<Microsoft.AspNetCore.Identity.SignInResult> CheckPasswordSignInAsync(
        IdentityUser user, string password, bool lockoutOnFailure)
        => base.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
}
