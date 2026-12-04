using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using Scriptorium_Nova.Web.ViewModels.Entries;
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
        var owner = TestData.CurrentUser("owner");
        var service = new WorldEntryTypeService(context, owner, new WorldAccessService(context, owner));
        EntryType firstFaction = first.EntryTypes.Single(type => type.Name == "Faction");
        EntryType secondFaction = second.EntryTypes.Single(type => type.Name == "Faction");

        Assert.True((await service.EditAsync(first.Id, firstFaction.Id,
            new EntryTypeFormViewModel { WorldId = second.Id, Name = "Guild" })).Succeeded);
        Assert.Equal(first.Id, firstFaction.WorldId);
        Assert.Equal("Faction", secondFaction.Name);
        Assert.True((await service.CreateAsync(first.Id, new EntryTypeFormViewModel
            { WorldId = second.Id, Name = "Spell" })).Succeeded);
        Assert.True((await service.CreateAsync(second.Id, new EntryTypeFormViewModel
            { Name = "Spell" })).Succeeded);
        Assert.True((await service.DeleteAsync(first.Id, first.EntryTypes.Single(type => type.Name == "Event").Id)).Succeeded);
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
    public async Task Database_RejectsCrossWorldTypeAssignments()
    {
        await using var context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, "owner");
        World second = TestData.AddWorld(context, "owner", "Second world");
        context.Entries.Add(new Entry
        {
            WorldId = first.Id,
            EntryTypeId = second.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Invalid entry",
            Summary = "A long enough summary.",
            CreatedById = "owner"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Service_RejectsCrossWorldTypesWithoutChangingEntry()
    {
        await using var context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, "owner");
        World second = TestData.AddWorld(context, "owner", "Second world");
        Entry entry = TestData.AddEntry(context, first.Id, "owner");
        var user = TestData.CurrentUser("owner");
        var service = new EntryService(context, user, new WorldAccessService(context, user));
        var model = new EntryFormViewModel
        {
            WorldId = first.Id,
            EntryTypeId = second.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Changed name",
            Summary = "A long enough summary."
        };

        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateAsync(model));
        await Assert.ThrowsAsync<NotFoundException>(() => service.EditAsync(entry.Id, model));
        await context.Entry(entry).ReloadAsync();
        Assert.Equal("Test entry", entry.Name);
        Assert.Equal(first.Id, entry.WorldId);
        Assert.Equal(first.Id, entry.EntryType.WorldId);
        Assert.Single(await context.Entries.ToListAsync());
    }

    [Fact]
    public async Task AdministratorWithoutOwnership_CannotManageOrReadPrivateTypes()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "admin");
        var user = TestData.CurrentUser("admin", isAdministrator: true);
        var admin = new WorldEntryTypeService(context, user, new WorldAccessService(context, user));
        int typeId = world.EntryTypes.Single(type => type.Name == "Faction").Id;

        await Assert.ThrowsAsync<NotFoundException>(() => admin.GetAllAsync(world.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => admin.CreateAsync(world.Id,
            new EntryTypeFormViewModel { Name = "Spell" }));
        await Assert.ThrowsAsync<NotFoundException>(() => admin.EditAsync(world.Id, typeId,
            new EntryTypeFormViewModel { Name = "Guild" }));
        await Assert.ThrowsAsync<NotFoundException>(() => admin.DeleteAsync(world.Id, typeId));
        var readable = new EntryTypeService(context, user);
        Assert.Empty(await readable.GetAllAsync());
        Assert.Empty(await readable.GetAllWithCountAsync());
        Assert.False(await readable.ExistsAsync(typeId));
        Assert.Null(await readable.GetDetailsAsync(typeId));
    }
}
