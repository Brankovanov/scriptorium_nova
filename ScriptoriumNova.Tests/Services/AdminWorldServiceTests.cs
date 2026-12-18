using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Admin;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class AdminWorldServiceTests : IDisposable
{
	private readonly TestDbFactory factory = new();

	public void Dispose() => factory.Dispose();

	private static AdminWorldService CreateService(ApplicationDbContext context, bool isAdministrator = true) =>
		new(context, TestData.CurrentUser("admin", isAdministrator));

	[Fact]
	public async Task GetAllAsync_ReturnsEveryWorldWithOwnerAndCounts()
	{
		using (ApplicationDbContext setup = factory.CreateContext())
		{
			World a = TestData.AddUserWithWorld(setup, "a", "Alpha world");
			TestData.AddUserWithWorld(setup, "b", "Beta world");
			TestData.AddEntry(setup, a.Id, "a");
		}

		await using ApplicationDbContext context = factory.CreateContext();

		List<AdminWorldListItemViewModel> list = (await CreateService(context).GetAllAsync()).ToList();

		Assert.Equal(new[] { "Alpha world", "Beta world" }, list.Select(w => w.Name));
		AdminWorldListItemViewModel alpha = list.Single(w => w.Name == "Alpha world");
		Assert.Equal("User a", alpha.OwnerName);
		Assert.Equal(1, alpha.EntriesCount);
		Assert.Equal(1, alpha.MembersCount);
	}

	[Fact]
	public async Task DeleteAsync_OnlyWorldOfItsOwner_RefusesAndKeepsIt()
	{
		int worldId;
		using (ApplicationDbContext setup = factory.CreateContext())
		{
			worldId = TestData.AddUserWithWorld(setup, "a").Id;
		}

		await using ApplicationDbContext context = factory.CreateContext();

		ServiceResult result = await CreateService(context).DeleteAsync(worldId);

		Assert.False(result.Succeeded);
		Assert.True(await context.Worlds.AnyAsync(w => w.Id == worldId));
	}

	[Fact]
	public async Task DeleteAsync_ExtraWorld_HidesWorldMembersAndEntries()
	{
		int extraWorldId;
		using (ApplicationDbContext setup = factory.CreateContext())
		{
			TestData.AddUserWithWorld(setup, "a", "Personal world");
			extraWorldId = TestData.AddWorld(setup, "a", "Extra world").Id;
			TestData.AddEntry(setup, extraWorldId, "a");
		}

		await using (ApplicationDbContext context = factory.CreateContext())
		{
			ServiceResult result = await CreateService(context).DeleteAsync(extraWorldId);
			Assert.True(result.Succeeded);
		}

		await using ApplicationDbContext verify = factory.CreateContext();
		Assert.False(await verify.Worlds.AnyAsync(w => w.Id == extraWorldId));
		Assert.False(await verify.Entries.AnyAsync());
		Assert.Equal(1, await verify.WorldMembers.CountAsync());
		Assert.Equal(1, await verify.Worlds.CountAsync());
		ActivityLogEntry log = Assert.Single(await verify.ActivityLogEntries.ToListAsync());
		Assert.Equal(("world.deleted_by_admin", extraWorldId, "admin", "a"), (log.Action, log.WorldId, log.ActorId, log.SubjectUserId));
	}

	[Fact]
	public async Task DeleteAsync_NonAdministrator_ThrowsForbidden()
	{
		await using ApplicationDbContext context = factory.CreateContext();

		await Assert.ThrowsAsync<ForbiddenException>(
			() => CreateService(context, isAdministrator: false).DeleteAsync(1));
	}

	[Fact]
	public async Task DeleteAsync_UnknownWorld_ThrowsNotFound()
	{
		await using ApplicationDbContext context = factory.CreateContext();

		await Assert.ThrowsAsync<NotFoundException>(() => CreateService(context).DeleteAsync(999));
	}
}