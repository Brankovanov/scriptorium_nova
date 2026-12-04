using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(), TestData.CurrentUser(id));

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
            new CurrentUserService(new Microsoft.AspNetCore.Http.HttpContextAccessor()));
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
}
