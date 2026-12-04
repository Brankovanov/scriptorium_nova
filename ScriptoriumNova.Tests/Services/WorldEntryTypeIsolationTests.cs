using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Admin;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldEntryTypeIsolationTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task OwnerChanges_DoNotModifyAnotherWorldsTypes()
    {
        await using var context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, "owner");
        World second = TestData.AddWorld(context, "owner", "Second world");
        var service = new AdminEntryTypeService(context, TestData.CurrentUser("owner", isAdministrator: true));
        EntryType firstFaction = first.EntryTypes.Single(type => type.Name == "Faction");
        EntryType secondFaction = second.EntryTypes.Single(type => type.Name == "Faction");

        Assert.True((await service.EditAsync(firstFaction.Id,
            new AdminEntryTypeFormViewModel { WorldId = second.Id, Name = "Guild" })).Succeeded);
        Assert.Equal(first.Id, firstFaction.WorldId);
        Assert.Equal("Faction", secondFaction.Name);
        Assert.True((await service.CreateAsync(new AdminEntryTypeFormViewModel
            { WorldId = first.Id, Name = "Spell" })).Succeeded);
        Assert.True((await service.CreateAsync(new AdminEntryTypeFormViewModel
            { WorldId = second.Id, Name = "Spell" })).Succeeded);
        Assert.True((await service.DeleteAsync(first.EntryTypes.Single(type => type.Name == "Event").Id)).Succeeded);
        Assert.True(await context.EntryTypes.AnyAsync(type => type.WorldId == second.Id && type.Name == "Event"));
        Assert.False(await context.EntryTypes.AnyAsync(type => type.WorldId == first.Id && type.Name == "Event"));
    }

    [Fact]
    public async Task Database_RejectsDuplicateNormalizedTypeNamesWithinOneWorld()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        context.EntryTypes.Add(new EntryType { WorldId = world.Id, Name = "fAcTiOn" });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task AdministratorWithoutOwnership_CannotManageOrReadPrivateTypes()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "admin");
        var user = TestData.CurrentUser("admin", isAdministrator: true);
        var admin = new AdminEntryTypeService(context, user);
        int typeId = world.EntryTypes.Single(type => type.Name == "Faction").Id;

        Assert.Empty(await admin.GetAllAsync());
        await Assert.ThrowsAsync<ForbiddenException>(() => admin.CreateAsync(
            new AdminEntryTypeFormViewModel { WorldId = world.Id, Name = "Spell" }));
        await Assert.ThrowsAsync<NotFoundException>(() => admin.EditAsync(typeId,
            new AdminEntryTypeFormViewModel { WorldId = world.Id, Name = "Guild" }));
        await Assert.ThrowsAsync<NotFoundException>(() => admin.DeleteAsync(typeId));
        var readable = new EntryTypeService(context, user);
        Assert.Empty(await readable.GetAllAsync());
        Assert.Empty(await readable.GetAllWithCountAsync());
        Assert.False(await readable.ExistsAsync(typeId));
        Assert.Null(await readable.GetDetailsAsync(typeId));
    }
}
