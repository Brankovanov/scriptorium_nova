using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Admin;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class AdminUserServiceTests : IDisposable
{
	private readonly TestIdentityHost host = new();

	public void Dispose() => host.Dispose();

	private static AdminUserService CreateService(
		IServiceScope scope,
		string currentUserId,
		bool isAdministrator = true) =>
		new(
			scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
			scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
			TestData.CurrentUser(currentUserId, isAdministrator));

	private static UserManager<ApplicationUser> Users(IServiceScope scope) =>
		scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

	[Fact]
	public async Task GetUsersAsync_ReturnsAdministratorLockedAndCurrentUserFlags()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator, RoleNames.User);
		ApplicationUser member = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member-1", RoleNames.User);
		await Users(scope).SetLockoutEnabledAsync(member, true);
		await Users(scope).SetLockoutEndDateAsync(member, DateTimeOffset.UtcNow.AddHours(1));

		List<AdminUserListItemViewModel> list = (await CreateService(scope, "admin-1").GetUsersAsync()).ToList();

		AdminUserListItemViewModel admin = list.Single(u => u.Id == "admin-1");
		AdminUserListItemViewModel other = list.Single(u => u.Id == "member-1");

		Assert.True(admin.IsAdministrator);
		Assert.True(admin.IsCurrentUser);
		Assert.False(admin.IsLocked);
		Assert.False(other.IsAdministrator);
		Assert.True(other.IsLocked);
		Assert.False(other.IsCurrentUser);
	}

	[Fact]
	public async Task LockAsync_NonAdministrator_ThrowsForbidden()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member-1", RoleNames.User);
		AdminUserService service = CreateService(scope, "member-1", isAdministrator: false);

		await Assert.ThrowsAsync<ForbiddenException>(() => service.LockAsync("member-1"));
	}

	[Fact]
	public async Task LockAsync_OtherUser_LocksTheAccount()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member-1", RoleNames.User);

		ServiceResult result = await CreateService(scope, "admin-1").LockAsync("member-1");

		Assert.True(result.Succeeded);
		ApplicationUser locked = (await Users(scope).FindByIdAsync("member-1"))!;
		Assert.True(await Users(scope).IsLockedOutAsync(locked));
	}

	[Fact]
	public async Task LockAsync_OwnAccount_Fails()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);

		ServiceResult result = await CreateService(scope, "admin-1").LockAsync("admin-1");

		Assert.False(result.Succeeded);
		ApplicationUser admin = (await Users(scope).FindByIdAsync("admin-1"))!;
		Assert.False(await Users(scope).IsLockedOutAsync(admin));
	}

	[Fact]
	public async Task LockAsync_UnknownUser_ThrowsNotFound()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);

		await Assert.ThrowsAsync<NotFoundException>(() => CreateService(scope, "admin-1").LockAsync("missing"));
	}

	[Fact]
	public async Task UnlockAsync_LockedUser_ClearsTheLock()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member-1", RoleNames.User);
		AdminUserService service = CreateService(scope, "admin-1");
		await service.LockAsync("member-1");

		ServiceResult result = await service.UnlockAsync("member-1");

		Assert.True(result.Succeeded);
		ApplicationUser unlocked = (await Users(scope).FindByIdAsync("member-1"))!;
		Assert.False(await Users(scope).IsLockedOutAsync(unlocked));
	}

	[Fact]
	public async Task SetAdministratorAsync_Promote_AddsTheRole()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "member-1", RoleNames.User);

		ServiceResult result = await CreateService(scope, "admin-1").SetAdministratorAsync("member-1", true);

		Assert.True(result.Succeeded);
		ApplicationUser promoted = (await Users(scope).FindByIdAsync("member-1"))!;
		Assert.True(await Users(scope).IsInRoleAsync(promoted, RoleNames.Administrator));
	}

	[Fact]
	public async Task SetAdministratorAsync_DemoteAnotherAdministrator_RemovesTheRole()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-2", RoleNames.Administrator);

		ServiceResult result = await CreateService(scope, "admin-1").SetAdministratorAsync("admin-2", false);

		Assert.True(result.Succeeded);
		ApplicationUser demoted = (await Users(scope).FindByIdAsync("admin-2"))!;
		Assert.False(await Users(scope).IsInRoleAsync(demoted, RoleNames.Administrator));
	}

	[Fact]
	public async Task SetAdministratorAsync_DemoteSelf_Fails()
	{
		using IServiceScope scope = host.CreateScope();
		await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "admin-1", RoleNames.Administrator);

		ServiceResult result = await CreateService(scope, "admin-1").SetAdministratorAsync("admin-1", false);

		Assert.False(result.Succeeded);
		ApplicationUser admin = (await Users(scope).FindByIdAsync("admin-1"))!;
		Assert.True(await Users(scope).IsInRoleAsync(admin, RoleNames.Administrator));
	}
}