using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Admin;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class AdminEntryTypeServiceTests : IDisposable
{
	private readonly TestDbFactory factory = new();

	public void Dispose() => factory.Dispose();

	private static AdminEntryTypeService CreateService(ApplicationDbContext context, bool isAdministrator = true) =>
		new(context, TestData.CurrentUser("admin", isAdministrator));

	private static AdminEntryTypeFormViewModel Form(string name, string? description = null) =>
		new() { Name = name, Description = description };

	[Fact]
	public async Task CreateAsync_AddsTheType()
	{
		await using (ApplicationDbContext context = factory.CreateContext())
		{
			ServiceResult result = await CreateService(context).CreateAsync(Form("  Spell  ", "Magic."));
			Assert.True(result.Succeeded);
		}

		await using ApplicationDbContext verify = factory.CreateContext();
		EntryType created = await verify.EntryTypes.SingleAsync(t => t.Name == "Spell");
		Assert.Equal("Magic.", created.Description);
	}

	[Fact]
	public async Task CreateAsync_DuplicateNameIgnoringCase_Fails()
	{
		await using ApplicationDbContext context = factory.CreateContext();

		ServiceResult result = await CreateService(context).CreateAsync(Form("faction"));

		Assert.False(result.Succeeded);
		Assert.Equal(5, await context.EntryTypes.CountAsync());
	}

	[Fact]
	public async Task CreateAsync_NonAdministrator_ThrowsForbidden()
	{
		await using ApplicationDbContext context = factory.CreateContext();

		await Assert.ThrowsAsync<ForbiddenException>(
			() => CreateService(context, isAdministrator: false).CreateAsync(Form("Spell")));
	}

	[Fact]
	public async Task EditAsync_KeepingOwnName_Succeeds()
	{
		await using (ApplicationDbContext context = factory.CreateContext())
		{
			ServiceResult result = await CreateService(context).EditAsync(1, Form("Faction", "Groups and powers."));
			Assert.True(result.Succeeded);
		}

		await using ApplicationDbContext verify = factory.CreateContext();
		Assert.Equal("Groups and powers.", (await verify.EntryTypes.FindAsync(1))!.Description);
	}

	[Fact]
	public async Task EditAsync_ToAnotherTypesName_Fails()
	{
		await using ApplicationDbContext context = factory.CreateContext();

		ServiceResult result = await CreateService(context).EditAsync(1, Form("Location"));

		Assert.False(result.Succeeded);
	}

	[Fact]
	public async Task EditAsync_UnknownType_ThrowsNotFound()
	{
		await using ApplicationDbContext context = factory.CreateContext();

		await Assert.ThrowsAsync<NotFoundException>(() => CreateService(context).EditAsync(999, Form("Spell")));
	}

	[Fact]
	public async Task DeleteAsync_UnusedType_RemovesIt()
	{
		await using (ApplicationDbContext context = factory.CreateContext())
		{
			ServiceResult result = await CreateService(context).DeleteAsync(5);
			Assert.True(result.Succeeded);
		}

		await using ApplicationDbContext verify = factory.CreateContext();
		Assert.Null(await verify.EntryTypes.FindAsync(5));
	}

	[Fact]
	public async Task DeleteAsync_UsedType_RefusesAndKeepsIt()
	{
		using (ApplicationDbContext setup = factory.CreateContext())
		{
			World world = TestData.AddUserWithWorld(setup, "owner");
			TestData.AddEntry(setup, world.Id, "owner", entryTypeId: 1);
		}

		await using ApplicationDbContext context = factory.CreateContext();

		ServiceResult result = await CreateService(context).DeleteAsync(1);

		Assert.False(result.Succeeded);
		Assert.Contains("1 entry", result.Error);
		Assert.NotNull(await context.EntryTypes.FindAsync(1));
	}

	[Fact]
	public async Task GetAllAsync_CountsEntriesAcrossAllWorlds()
	{
		using (ApplicationDbContext setup = factory.CreateContext())
		{
			World a = TestData.AddUserWithWorld(setup, "a");
			World b = TestData.AddUserWithWorld(setup, "b");
			TestData.AddEntry(setup, a.Id, "a", entryTypeId: 1);
			TestData.AddEntry(setup, b.Id, "b", entryTypeId: 1);
		}

		await using ApplicationDbContext context = factory.CreateContext();

		List<AdminEntryTypeListItemViewModel> list = (await CreateService(context).GetAllAsync()).ToList();

		Assert.Equal(2, list.Single(t => t.Name == "Faction").EntriesCount);
		Assert.Equal(0, list.Single(t => t.Name == "Event").EntriesCount);
	}
}