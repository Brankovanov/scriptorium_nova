using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class UserSessionStore
{
    public const string ClaimType = "scriptorium:session";
    private readonly DbContextOptions<ApplicationDbContext> dbOptions;
    private readonly IdentityOptions identityOptions;

    public UserSessionStore(DbContextOptions<ApplicationDbContext> dbOptions, IOptions<IdentityOptions> identityOptions)
    {
        this.dbOptions = dbOptions;
        this.identityOptions = identityOptions.Value;
    }

    public string? GetUserId(ClaimsPrincipal? principal) =>
        principal?.FindFirstValue(identityOptions.ClaimsIdentity.UserIdClaimType);

    public static string? GetSessionId(ClaimsPrincipal? principal)
    {
        string[] values = principal?.FindAll(ClaimType).Select(claim => claim.Value).ToArray() ?? [];
        return values.Length == 1 && values[0].Length == 64 && values[0].All(Uri.IsHexDigit)
            ? values[0] : null;
    }

    public async Task CreateAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        string userId = GetUserId(principal) ?? throw new InvalidOperationException("Missing user ID.");
        string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using ApplicationDbContext db = new(dbOptions);
        db.Set<UserSession>().Add(new UserSession { Id = id, UserId = userId });
        await db.SaveChangesAsync(cancellationToken);
        if (principal.Identity is not ClaimsIdentity identity) throw new InvalidOperationException("Missing identity.");
        identity.AddClaim(new Claim(ClaimType, id));
    }

    public async Task<bool> IsValidAsync(ClaimsPrincipal? principal, CancellationToken cancellationToken = default)
    {
        await using ApplicationDbContext db = new(dbOptions);
        return await IsValidAsync(principal, db, cancellationToken);
    }

    public Task<bool> IsValidAsync(ClaimsPrincipal? principal, ApplicationDbContext db, CancellationToken cancellationToken = default)
    {
        if (principal?.Identity?.IsAuthenticated != true) return Task.FromResult(false);
        string? id = GetSessionId(principal);
        string? userId = GetUserId(principal);
        if (id == null || string.IsNullOrEmpty(userId)) return Task.FromResult(false);
        return db.UserSessions.AsNoTracking()
            .AnyAsync(session => session.Id == id && session.UserId == userId, cancellationToken);
    }

    public async Task RevokeAsync(ClaimsPrincipal? principal, CancellationToken cancellationToken = default)
    {
        string? id = GetSessionId(principal);
        string? userId = GetUserId(principal);
        if (id == null || string.IsNullOrEmpty(userId)) return;
        await using ApplicationDbContext db = new(dbOptions);
        await db.Set<UserSession>().Where(session => session.Id == id && session.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
