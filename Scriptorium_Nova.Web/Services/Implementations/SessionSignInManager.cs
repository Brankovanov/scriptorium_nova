using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class SessionSignInManager : SignInManager<ApplicationUser>
{
    public SessionSignInManager(UserManager<ApplicationUser> users, IHttpContextAccessor accessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory, IOptions<IdentityOptions> options,
        ILogger<SignInManager<ApplicationUser>> logger, IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation)
        : base(users, accessor, claimsFactory, options, logger, schemes, confirmation) { }

    public override async Task RefreshSignInAsync(ApplicationUser user)
    {
        AuthenticateResult auth = await Context.AuthenticateAsync(AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal?.Identity?.IsAuthenticated != true ||
            UserManager.GetUserId(auth.Principal) != await UserManager.GetUserIdAsync(user))
        {
            Logger.LogError("RefreshSignInAsync requires the same authenticated user.");
            return;
        }
        string? sessionId = UserSessionStore.GetSessionId(auth.Principal);
        if (sessionId == null) throw new InvalidOperationException("Missing authentication session.");
        List<Claim> claims = [new Claim(UserSessionStore.ClaimType, sessionId)];
        foreach (string type in new[] { ClaimTypes.AuthenticationMethod, "amr" })
        {
            Claim? claim = auth.Principal.FindFirst(type);
            if (claim != null) claims.Add(claim);
        }
        await SignInWithClaimsAsync(user, auth.Properties, claims);
    }
}
