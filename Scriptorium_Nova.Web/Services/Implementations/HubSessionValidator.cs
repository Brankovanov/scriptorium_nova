using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class HubSessionValidator : IHubSessionValidator
{
    private readonly UserManager<ApplicationUser> users;
    private readonly UserSessionStore sessions;
    private readonly ApplicationDbContext context;

    public HubSessionValidator(UserManager<ApplicationUser> users, UserSessionStore sessions, ApplicationDbContext context)
    {
        this.users = users;
        this.sessions = sessions;
        this.context = context;
    }

    public async Task<bool> IsValidAsync(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true || !await sessions.IsValidAsync(principal, context)) return false;
        string? userId = users.GetUserId(principal);
        string? stamp = principal.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType);
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(stamp)) return false;
        ApplicationUser? user = await users.FindByIdAsync(userId);
        if (user == null || await users.IsLockedOutAsync(user)) return false;
        return string.Equals(stamp, await users.GetSecurityStampAsync(user), StringComparison.Ordinal);
    }
}
