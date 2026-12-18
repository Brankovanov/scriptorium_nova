using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class UserSessionCookieEvents : CookieAuthenticationEvents
{
    private static readonly object SignedInPrincipalKey = new();
    private readonly UserSessionStore sessions;

    public UserSessionCookieEvents(UserSessionStore sessions) => this.sessions = sessions;

    public override async Task SigningIn(CookieSigningInContext context)
    {
        ClaimsPrincipal principal = context.Principal ?? throw new InvalidOperationException("Missing principal.");
        if (principal.HasClaim(claim => claim.Type == UserSessionStore.ClaimType))
        {
            ClaimsPrincipal? previous = ReadCookiePrincipal(context.HttpContext, context.Options);
            if (UserSessionStore.GetSessionId(principal) == null ||
                UserSessionStore.GetSessionId(principal) != UserSessionStore.GetSessionId(previous) ||
                sessions.GetUserId(principal) != sessions.GetUserId(previous) ||
                !await sessions.IsValidAsync(principal, context.HttpContext.RequestAborted))
                throw new InvalidOperationException("Cannot refresh a revoked authentication session.");
        }
        else
        {
            await sessions.RevokeAsync(ReadCookiePrincipal(context.HttpContext, context.Options), context.HttpContext.RequestAborted);
            if (context.HttpContext.Items[SignedInPrincipalKey] is ClaimsPrincipal signedIn)
                await sessions.RevokeAsync(signedIn, context.HttpContext.RequestAborted);
            await sessions.CreateAsync(principal, context.HttpContext.RequestAborted);
        }
        context.HttpContext.Items[SignedInPrincipalKey] = principal;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (!await sessions.IsValidAsync(context.Principal, context.HttpContext.RequestAborted))
        {
            context.RejectPrincipal();
            return;
        }
        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }

    public override async Task SigningOut(CookieSigningOutContext context)
    {
        ClaimsPrincipal? principal = ReadCookiePrincipal(context.HttpContext, context.Options);
        await sessions.RevokeAsync(principal, context.HttpContext.RequestAborted);
        if (context.HttpContext.Items[SignedInPrincipalKey] is ClaimsPrincipal signedIn)
            await sessions.RevokeAsync(signedIn, context.HttpContext.RequestAborted);
    }

    private static ClaimsPrincipal? ReadCookiePrincipal(HttpContext context, CookieAuthenticationOptions options)
    {
        string? cookie = options.CookieManager.GetRequestCookie(context, options.Cookie.Name!);
        byte[]? binding = context.Features.Get<Microsoft.AspNetCore.Http.Features.ITlsTokenBindingFeature>()?.GetProvidedTokenBindingId();
        string? purpose = binding == null ? null : Convert.ToBase64String(binding);
        return string.IsNullOrEmpty(cookie) ? null : options.TicketDataFormat.Unprotect(cookie, purpose)?.Principal;
    }

    public static Task PreserveSessionOnRefresh(SecurityStampRefreshingPrincipalContext context)
    {
        string? id = UserSessionStore.GetSessionId(context.CurrentPrincipal);
        if (id == null || context.NewPrincipal?.Identity is not ClaimsIdentity identity)
        {
            context.NewPrincipal = null;
            return Task.CompletedTask;
        }
        foreach (Claim claim in identity.FindAll(UserSessionStore.ClaimType).ToArray()) identity.RemoveClaim(claim);
        identity.AddClaim(new Claim(UserSessionStore.ClaimType, id));
        return Task.CompletedTask;
    }
}
