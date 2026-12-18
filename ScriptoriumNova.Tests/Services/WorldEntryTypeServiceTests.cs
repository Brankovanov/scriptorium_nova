using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldEntryTypeServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    private static WorldEntryTypeService Service(ApplicationDbContext context, string userId = "owner", bool admin = false)
    {
        var user = TestData.CurrentUser(userId, admin);
        return new WorldEntryTypeService(context, user, new WorldAccessService(context, user));
    }

    [Fact]
    public async Task OwnerWithoutAdminRole_CanCreateEditAndDeleteType()
    {
        await using var context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, "owner");
        var service = Service(context);
        Assert.Equal(world.Name, (await service.GetForCreateAsync(world.Id)).WorldName);
        Assert.True((await service.CreateAsync(world.Id,
            new EntryTypeFormViewModel { WorldId = 999, Name = "  Spell  ", Description = " Magic. " })).Succeeded);
        var spell = await context.EntryTypes.SingleAsync(type => type.Name == "Spell");
        Assert.Equal(world.Id, spell.WorldId);
        Assert.Equal("Magic.", spell.Description);
        var form = await service.GetForEditAsync(world.Id, spell.Id);
        Assert.Equal("Spell", form.Name);
        Assert.Equal(world.Name, form.WorldName);
        Assert.True((await service.EditAsync(world.Id, spell.Id,
            new EntryTypeFormViewModel { Name = "  Spell  ", Description = " " })).Succeeded);
        Assert.Null(spell.Description);
        Assert.True((await service.DeleteAsync(world.Id, spell.Id)).Succeeded);
        Assert.Null(await context.EntryTypes.FindAsync(spell.Id));
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal(("entry_type.deleted", world.Id, "owner"), (log.Action, log.WorldId, log.ActorId));
    }

    [Fact]
    public async Task DuplicateNames_AreRejectedOnlyWithinTheSameWorld()
    {
        await using var context = factory.CreateContext();
        var first = TestData.AddUserWithWorld(context, "owner");
        var second = TestData.AddWorld(context, "owner", "Second world");
        var service = Service(context);
        var duplicate = await service.CreateAsync(first.Id, new EntryTypeFormViewModel { Name = "fAcTiOn" });
        Assert.False(duplicate.Succeeded);
        Assert.Contains("already exists", duplicate.Error);
        var faction = first.EntryTypes.Single(type => type.Name == "Faction");
        Assert.False((await service.EditAsync(first.Id, faction.Id,
            new EntryTypeFormViewModel { Name = "location" })).Succeeded);
        Assert.Equal("Faction", faction.Name);
        Assert.True((await service.CreateAsync(first.Id, new EntryTypeFormViewModel { Name = "Spell" })).Succeeded);
        Assert.True((await service.CreateAsync(second.Id, new EntryTypeFormViewModel { Name = "Spell" })).Succeeded);
    }

    [Fact]
    public async Task ListAndDeletion_AreWorldScopedAndProtectUsedTypes()
    {
        await using var context = factory.CreateContext();
        var first = TestData.AddUserWithWorld(context, "owner");
        var second = TestData.AddWorld(context, "owner", "Second world");
        var entry = TestData.AddEntry(context, first.Id, "owner");
        var service = Service(context);
        var list = await service.GetAllAsync(first.Id);
        Assert.Equal(5, list.EntryTypes.Count());
        Assert.All(list.EntryTypes, type => Assert.Equal(first.Id, type.WorldId));
        Assert.Equal(1, list.EntryTypes.Single(type => type.Name == "Faction").EntriesCount);
        Assert.All((await service.GetAllAsync(second.Id)).EntryTypes, type => Assert.Equal(0, type.EntriesCount));
        var confirmation = await service.GetForDeleteAsync(first.Id, entry.EntryTypeId);
        Assert.Equal(1, confirmation.EntriesCount);
        Assert.Equal(0, confirmation.RelationshipTypesCount);
        var result = await service.DeleteAsync(first.Id, entry.EntryTypeId);
        Assert.False(result.Succeeded);
        Assert.Contains("Reassign active entries", result.Error);
        Assert.NotNull(await context.EntryTypes.FindAsync(entry.EntryTypeId));
    }

    [Fact]
    public async Task DeleteIsBlockedWhenRelationshipTypesAllowTheEntryType()
    {
        await using var context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, "owner");
        var entryType = world.EntryTypes.Single(type => type.Name == "Faction");
        RelationshipType relationshipType = new() { WorldId = world.Id, Name = "based in" };
        relationshipType.SourceEntryTypes.Add(new RelationshipTypeSourceEntryType
        {
            WorldId = world.Id,
            EntryTypeId = entryType.Id
        });
        context.RelationshipTypes.Add(relationshipType);
        await context.SaveChangesAsync();
        var service = Service(context);

        var confirmation = await service.GetForDeleteAsync(world.Id, entryType.Id);
        Assert.Equal(0, confirmation.EntriesCount);
        Assert.Equal(1, confirmation.RelationshipTypesCount);
        var result = await service.DeleteAsync(world.Id, entryType.Id);
        Assert.False(result.Succeeded);
        Assert.Contains("relationship type", result.Error);
        Assert.NotNull(await context.EntryTypes.FindAsync(entryType.Id));
    }

    [Theory]
    [InlineData(WorldRole.Reader, false)]
    [InlineData(WorldRole.Author, false)]
    [InlineData(WorldRole.Reader, true)]
    [InlineData(WorldRole.Author, true)]
    [InlineData(WorldRole.Owner, false)]
    public async Task NonOwnerMembers_CannotUseAnyManagementOperation(WorldRole role, bool admin)
    {
        await using var context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "member");
        TestData.AddMember(context, world.Id, "member", role);
        var service = Service(context, "member", admin);
        int id = world.EntryTypes.First().Id;
        var form = new EntryTypeFormViewModel { Name = "Spell" };
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetAllAsync(world.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetForCreateAsync(world.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetForEditAsync(world.Id, id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetForDeleteAsync(world.Id, id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(world.Id, form));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.EditAsync(world.Id, id, form));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteAsync(world.Id, id));
        Assert.Equal(5, await context.EntryTypes.CountAsync());
    }

    [Fact]
    public async Task TypeIdFromAnotherOwnedWorld_IsRejected()
    {
        await using var context = factory.CreateContext();
        var first = TestData.AddUserWithWorld(context, "owner");
        var second = TestData.AddWorld(context, "owner", "Second world");
        var service = Service(context);
        int id = second.EntryTypes.First().Id;
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetForEditAsync(first.Id, id));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetForDeleteAsync(first.Id, id));
        await Assert.ThrowsAsync<NotFoundException>(() => service.EditAsync(first.Id, id, new EntryTypeFormViewModel { Name = "Guild" }));
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(first.Id, id));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAllAsync(int.MaxValue));
        Assert.Equal(10, await context.EntryTypes.CountAsync());
    }
}
