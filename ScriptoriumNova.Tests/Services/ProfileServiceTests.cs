using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class ProfileServiceTests : IDisposable
{
    private readonly TestIdentityHost host = new();
    public void Dispose() => host.Dispose();

    private static ProfileService Service(IServiceScope scope, string id) => new(
        scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(), TestData.CurrentUser(id),
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());

    [Fact]
    public async Task Get_ReturnsOnlyCurrentAccountDetails()
    {
        using IServiceScope scope = host.CreateScope();
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "other", RoleNames.Administrator);
        var model = await Service(scope, "me").GetAsync();
        Assert.Equal("User me", model.DisplayName);
        Assert.Equal("me@test.local", model.Email);
        Assert.False(model.EmailConfirmed);
        Assert.Equal(new[] { RoleNames.User }, model.Roles);
    }

    [Fact]
    public async Task Update_PersistsTrimmedNameWithoutChangingAccountOrWorlds()
    {
        string stamp;
        using (IServiceScope scope = host.CreateScope())
        {
            ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
            await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "other", RoleNames.User);
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.AddPasswordAsync(user, "Test-Passw0rd!")).Succeeded);
            stamp = user.SecurityStamp!;
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            TestData.AddWorld(context, "me", "Original world");
            Assert.True((await Service(scope, "me").UpdateDisplayNameAsync("  New name  ")).Succeeded);
        }
        using IServiceScope verify = host.CreateScope();
        var verifyUsers = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser saved = (await verifyUsers.FindByIdAsync("me"))!;
        Assert.Equal("New name", saved.DisplayName);
        Assert.Equal("me@test.local", saved.Email);
        Assert.Equal("me@test.local", saved.UserName);
        Assert.Equal(stamp, saved.SecurityStamp);
        Assert.True(await verifyUsers.CheckPasswordAsync(saved, "Test-Passw0rd!"));
        Assert.Equal(new[] { RoleNames.User }, await verifyUsers.GetRolesAsync(saved));
        Assert.Equal("User other", (await verifyUsers.FindByIdAsync("other"))!.DisplayName);
        var verifyContext = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("Original world", (await verifyContext.Worlds.SingleAsync()).Name);
        Assert.Equal("New name", await verifyContext.Worlds.Select(world => world.Owner.DisplayName).SingleAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(41)]
    public async Task Update_InvalidTrimmedLengthIsRejected(int length)
    {
        using IServiceScope scope = host.CreateScope();
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        var result = await Service(scope, "me").UpdateDisplayNameAsync("  " + new string('x', length) + "  ");
        Assert.False(result.Succeeded);
        Assert.NotNull(result.Error);
        using IServiceScope verify = host.CreateScope();
        Assert.Equal("User me", (await Service(verify, "me").GetAsync()).DisplayName);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(40)]
    public async Task Update_BoundaryLengthsAreAccepted(int length)
    {
        using IServiceScope scope = host.CreateScope();
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        Assert.True((await Service(scope, "me").UpdateDisplayNameAsync(new string('x', length))).Succeeded);
    }

    [Fact]
    public async Task MissingAccount_IsExplicitlyRejectedForReadsAndWrites()
    {
        using IServiceScope scope = host.CreateScope();
        await Assert.ThrowsAsync<NotFoundException>(() => Service(scope, "missing").GetAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => Service(scope, "missing").UpdateDisplayNameAsync("New name"));
    }

    [Fact]
    public async Task AnonymousUser_IsRejectedForReadsAndWrites()
    {
        using IServiceScope scope = host.CreateScope();
        var service = new ProfileService(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            new CurrentUserService(new Microsoft.AspNetCore.Http.HttpContextAccessor()),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetAsync());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateDisplayNameAsync("Name"));
    }

    [Fact]
    public async Task IdentityUpdateFailure_IsReportedAndDoesNotPersistName()
    {
        using IServiceScope scope = host.CreateScope();
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "other", RoleNames.User);
        user.UserName = "other@test.local";
        var result = await Service(scope, "me").UpdateDisplayNameAsync("New name");
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        using IServiceScope verify = host.CreateScope();
        Assert.Equal("User me", (await Service(verify, "me").GetAsync()).DisplayName);
    }

    [Theory]
    [InlineData("Wrong-Passw0rd!", "New-Passw0rd!", false)]
    [InlineData("Test-Passw0rd!", "weak", false)]
    [InlineData("Test-Passw0rd!", "lowercase123!", false)]
    [InlineData("Test-Passw0rd!", "New-Passw0rd!", true)]
    [InlineData("Test-Passw0rd!", " New-Passw0rd! ", true)]
    public async Task PasswordChange_UsesIdentityPolicyAndChangesOnlyCurrentAccount(string current, string next, bool success)
    {
        string stamp;
        using (IServiceScope scope = host.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            ApplicationUser me = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
            ApplicationUser other = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "other", RoleNames.User);
            Assert.True((await users.AddPasswordAsync(me, "Test-Passw0rd!")).Succeeded);
            Assert.True((await users.AddPasswordAsync(other, "Test-Passw0rd!")).Succeeded);
            stamp = me.SecurityStamp!;
            var result = await Service(scope, "me").ChangePasswordAsync(current, next);
            Assert.Equal(success, result.Succeeded);
            if (!success) Assert.False(string.IsNullOrWhiteSpace(result.Error));
        }
        using IServiceScope verify = host.CreateScope();
        var verifyUsers = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser saved = (await verifyUsers.FindByIdAsync("me"))!;
        Assert.True(await verifyUsers.CheckPasswordAsync(saved, success ? next : "Test-Passw0rd!"));
        Assert.Equal(!success, await verifyUsers.CheckPasswordAsync(saved, "Test-Passw0rd!"));
        Assert.Equal(success, stamp != saved.SecurityStamp);
        Assert.Equal("me@test.local", saved.Email);
        Assert.Equal("User me", saved.DisplayName);
        Assert.True(await verifyUsers.CheckPasswordAsync((await verifyUsers.FindByIdAsync("other"))!, "Test-Passw0rd!"));
        var logs = await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>().ActivityLogEntries.ToListAsync();
        if (success)
        {
            var log = Assert.Single(logs);
            Assert.Equal(("account.password_changed", "me", "me"), (log.Action, log.ActorId, log.SubjectUserId));
            Assert.Null(log.Detail);
        }
        else Assert.Empty(logs);
    }

    [Fact]
    public async Task PasswordChange_AuditFailureRollsBackPasswordAndSecurityStamp()
    {
        string stamp;
        using (IServiceScope scope = host.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
            Assert.True((await users.AddPasswordAsync(user, "Test-Passw0rd!")).Succeeded);
            stamp = user.SecurityStamp!;
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_profile_audit BEFORE INSERT ON ActivityLogEntries BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
            await Assert.ThrowsAsync<DbUpdateException>(() => Service(scope, "me").ChangePasswordAsync("Test-Passw0rd!", "New-Passw0rd!"));
        }
        using IServiceScope verify = host.CreateScope();
        var verifyUsers = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser saved = (await verifyUsers.FindByIdAsync("me"))!;
        Assert.True(await verifyUsers.CheckPasswordAsync(saved, "Test-Passw0rd!"));
        Assert.False(await verifyUsers.CheckPasswordAsync(saved, "New-Passw0rd!"));
        Assert.Equal(stamp, saved.SecurityStamp);
        Assert.Empty(await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>().ActivityLogEntries.ToListAsync());
    }

    [Fact]
    public async Task PasswordChange_MissingAndAnonymousAccountsAreRejected()
    {
        using IServiceScope scope = host.CreateScope();
        await Assert.ThrowsAsync<NotFoundException>(() => Service(scope, "missing").ChangePasswordAsync("Old", "New"));
        var anonymous = new ProfileService(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            new CurrentUserService(new Microsoft.AspNetCore.Http.HttpContextAccessor()),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        await Assert.ThrowsAsync<ForbiddenException>(() => anonymous.ChangePasswordAsync("Old", "New"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PasswordChange_RefreshPreservesPersistenceAndRejectsOldSession(bool persistent)
    {
        using IServiceScope scope = host.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        Assert.True((await users.AddPasswordAsync(user, "Test-Passw0rd!")).Succeeded);
        var authentication = Substitute.For<IAuthenticationService>();
        var httpServices = new ServiceCollection();
        httpServices.AddSingleton(authentication);
        using ServiceProvider httpProvider = httpServices.BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = httpProvider };
        var accessor = new HttpContextAccessor { HttpContext = http };
        var signIn = new SignInManager<ApplicationUser>(users, accessor,
            scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Options.Create(new IdentityOptions()),
            scope.ServiceProvider.GetRequiredService<ILogger<SignInManager<ApplicationUser>>>(),
            Substitute.For<IAuthenticationSchemeProvider>(), new DefaultUserConfirmation<ApplicationUser>());
        var oldPrincipal = await signIn.CreateUserPrincipalAsync(user);
        http.User = oldPrincipal;
        var properties = new AuthenticationProperties { IsPersistent = persistent };
        authentication.AuthenticateAsync(http, IdentityConstants.ApplicationScheme).Returns(
            AuthenticateResult.Success(new AuthenticationTicket(oldPrincipal, properties, IdentityConstants.ApplicationScheme)));
        ClaimsPrincipal? refreshed = null;
        AuthenticationProperties? refreshedProperties = null;
        await authentication.SignInAsync(http, IdentityConstants.ApplicationScheme,
            Arg.Do<ClaimsPrincipal>(principal => refreshed = principal),
            Arg.Do<AuthenticationProperties>(value => refreshedProperties = value));
        Assert.True((await Service(scope, "me").ChangePasswordAsync("Test-Passw0rd!", "New-Passw0rd!")).Succeeded);
        await signIn.RefreshSignInAsync(user);
        Assert.NotNull(refreshed);
        Assert.Equal(persistent, refreshedProperties!.IsPersistent);
        Assert.Null(await signIn.ValidateSecurityStampAsync(oldPrincipal));
        Assert.NotNull(await signIn.ValidateSecurityStampAsync(refreshed));
    }
}
