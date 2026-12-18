using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Hubs;

public sealed class HubSessionValidatorTests : IDisposable
{
    private readonly TestIdentityHost host = new(services => services.AddScoped<UserSessionStore>());
    public void Dispose() => host.Dispose();

    [Fact]
    public async Task ValidSessionBecomesInvalidWhenSecurityStampChanges()
    {
        using var scope = host.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member");
        ClaimsPrincipal principal = Principal(users, user);
        var sessions = scope.ServiceProvider.GetRequiredService<UserSessionStore>();
        await sessions.CreateAsync(principal);
        var validator = new HubSessionValidator(users, sessions, scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());

        Assert.True(await validator.IsValidAsync(principal));
        Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
        Assert.False(await validator.IsValidAsync(principal));
        ClaimsPrincipal refreshed = Principal(users, user);
        ((ClaimsIdentity)refreshed.Identity!).AddClaim(new Claim(UserSessionStore.ClaimType, UserSessionStore.GetSessionId(principal)!));
        Assert.True(await validator.IsValidAsync(refreshed));
        await sessions.RevokeAsync(refreshed);
        Assert.False(await validator.IsValidAsync(refreshed));
    }

    [Fact]
    public async Task LockedDeletedAndMalformedSessionsAreRejected()
    {
        using var scope = host.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member");
        ClaimsPrincipal principal = Principal(users, user);
        var sessions = scope.ServiceProvider.GetRequiredService<UserSessionStore>();
        await sessions.CreateAsync(principal);
        var validator = new HubSessionValidator(users, sessions, scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());

        Assert.False(await validator.IsValidAsync(null));
        Assert.False(await validator.IsValidAsync(new ClaimsPrincipal(new ClaimsIdentity())));
        Assert.False(await validator.IsValidAsync(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id)], "test"))));
        Assert.True((await users.SetLockoutEnabledAsync(user, true)).Succeeded);
        Assert.True((await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddHours(1))).Succeeded);
        Assert.False(await validator.IsValidAsync(principal));
        Assert.True((await users.DeleteAsync(user)).Succeeded);
        Assert.False(await validator.IsValidAsync(principal));
    }

    private static ClaimsPrincipal Principal(UserManager<ApplicationUser> users, ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(users.Options.ClaimsIdentity.UserIdClaimType, user.Id),
            new Claim(users.Options.ClaimsIdentity.SecurityStampClaimType, user.SecurityStamp!)
        ], "test"));
}
