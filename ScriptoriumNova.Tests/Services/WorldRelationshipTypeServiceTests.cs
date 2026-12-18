using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.RelationshipTypes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldRelationshipTypeServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static WorldRelationshipTypeService CreateService(
        ApplicationDbContext context,
        string userId = "owner",
        bool isAdministrator = false)
    {
        var user = TestData.CurrentUser(userId, isAdministrator);
        return new WorldRelationshipTypeService(context, user, new WorldAccessService(context, user));
    }

    [Fact]
    public async Task Owner_CanCreateEditListAndDeleteRelationshipType()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, "owner");
        int factionId = world.EntryTypes.Single(type => type.Name == "Faction").Id;
        int locationId = world.EntryTypes.Single(type => type.Name == "Location").Id;
        WorldRelationshipTypeService service = CreateService(context);

        RelationshipTypeFormViewModel createForm = await service.GetForCreateAsync(world.Id);
        Assert.Equal(5, createForm.EntryTypes.Count);
        Assert.True((await service.CreateAsync(world.Id, new RelationshipTypeFormViewModel
        {
            Name = "  based in  ",
            InverseName = "  base of  ",
            SourceEntryTypeIds = [factionId],
            TargetEntryTypeIds = [locationId]
        })).Succeeded);

        var created = await context.RelationshipTypes.SingleAsync(type => type.WorldId == world.Id && type.Name == "based in");
        Assert.Equal("base of", created.InverseName);
        Assert.Equal(factionId, (await service.GetForEditAsync(world.Id, created.Id)).SourceEntryTypeIds.Single());
        Assert.Equal(locationId, (await service.GetForEditAsync(world.Id, created.Id)).TargetEntryTypeIds.Single());

        Assert.True((await service.EditAsync(world.Id, created.Id, new RelationshipTypeFormViewModel
        {
            Name = "member of",
            InverseName = " ",
            SourceEntryTypeIds = [locationId],
            TargetEntryTypeIds = []
        })).Succeeded);

        await context.Entry(created).ReloadAsync();
        Assert.Equal("member of", created.Name);
        Assert.Null(created.InverseName);
        Assert.Equal(locationId, await context.RelationshipTypeSourceEntryTypes
            .Where(allowed => allowed.RelationshipTypeId == created.Id)
            .Select(allowed => allowed.EntryTypeId).SingleAsync());
        Assert.False(await context.RelationshipTypeTargetEntryTypes.AnyAsync(allowed => allowed.RelationshipTypeId == created.Id));

        RelationshipType linkedType = new() { WorldId = world.Id, Name = "located in" };
        context.RelationshipTypes.Add(linkedType);
        var linkedSource = TestData.AddEntry(context, world.Id, "owner", "Linked source", factionId);
        var linkedTarget = TestData.AddEntry(context, world.Id, "owner", "Linked target", locationId);
        await context.SaveChangesAsync();
        context.Relationships.Add(new Relationship
        {
            WorldId = world.Id,
            RelationshipTypeId = linkedType.Id,
            SourceEntryId = linkedSource.Id,
            TargetEntryId = linkedTarget.Id
        });
        await context.SaveChangesAsync();
        ServiceResult narrowing = await service.EditAsync(world.Id, linkedType.Id,
            new RelationshipTypeFormViewModel { Name = "located in", SourceEntryTypeIds = [locationId] });
        Assert.False(narrowing.Succeeded);
        Assert.Contains("existing relationships", narrowing.Error);
        Assert.Empty(await context.RelationshipTypeSourceEntryTypes
            .Where(allowed => allowed.RelationshipTypeId == linkedType.Id).ToListAsync());

        RelationshipTypeListItemViewModel listed = Assert.Single((await service.GetAllAsync(world.Id)).RelationshipTypes,
            type => type.Id == created.Id);
        Assert.Equal("member of", listed.Name);
        Assert.Equal(new[] { "Location" }, listed.SourceEntryTypeNames);
        Assert.Empty(listed.TargetEntryTypeNames);
        Assert.True((await service.DeleteAsync(world.Id, created.Id)).Succeeded);
        Assert.False(await context.RelationshipTypes.AnyAsync(type => type.Id == created.Id));
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal(("relationship_type.deleted", world.Id, "owner"), (log.Action, log.WorldId, log.ActorId));
    }

    [Fact]
    public async Task NamesAreUniquePerWorld_AndEntryTypeIdsAreValidatedAgainstWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        var first = TestData.AddUserWithWorld(context, "owner", "First");
        var second = TestData.AddWorld(context, "owner", "Second");
        WorldRelationshipTypeService service = CreateService(context);
        RelationshipType existing = new() { WorldId = first.Id, Name = "based in" };
        context.RelationshipTypes.Add(existing);
        await context.SaveChangesAsync();

        ServiceResult duplicate = await service.CreateAsync(first.Id,
            new RelationshipTypeFormViewModel { Name = "BASED IN" });
        Assert.False(duplicate.Succeeded);
        Assert.Contains("already exists", duplicate.Error);
        Assert.True((await service.CreateAsync(second.Id,
            new RelationshipTypeFormViewModel { Name = "based in" })).Succeeded);

        int foreignEntryTypeId = second.EntryTypes.First().Id;
        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateAsync(first.Id,
            new RelationshipTypeFormViewModel { Name = "foreign type", SourceEntryTypeIds = [foreignEntryTypeId] }));
        Assert.False(await context.RelationshipTypes.AnyAsync(type => type.Name == "foreign type"));
    }

    [Fact]
    public async Task DeleteIsBlockedWhileUsed_AndAllManagementRequiresWorldOwner()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, "owner");
        var otherWorld = TestData.AddWorld(context, "owner", "Other world");
        RelationshipType type = new() { WorldId = world.Id, Name = "based in" };
        context.RelationshipTypes.Add(type);
        await context.SaveChangesAsync();
        var source = TestData.AddEntry(context, world.Id, "owner", "Source");
        var target = TestData.AddEntry(context, world.Id, "owner", "Target");
        context.Relationships.Add(new Relationship
        {
            SourceEntryId = source.Id,
            TargetEntryId = target.Id,
            RelationshipTypeId = type.Id,
            WorldId = world.Id
        });
        await context.SaveChangesAsync();

        WorldRelationshipTypeService service = CreateService(context);
        Assert.Equal(1, (await service.GetForDeleteAsync(world.Id, type.Id)).RelationshipsCount);
        ServiceResult delete = await service.DeleteAsync(world.Id, type.Id);
        Assert.False(delete.Succeeded);
        Assert.Contains("Remove those relationships", delete.Error);
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetForEditAsync(otherWorld.Id, type.Id));

        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        TestData.AddUser(context, "author");
        TestData.AddMember(context, world.Id, "author", WorldRole.Author);
        foreach ((string userId, bool admin) in new[] { ("reader", false), ("author", false), ("reader", true) })
        {
            WorldRelationshipTypeService memberService = CreateService(context, userId, admin);
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.GetAllAsync(world.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.GetForCreateAsync(world.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.GetForEditAsync(world.Id, type.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.GetForDeleteAsync(world.Id, type.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.CreateAsync(world.Id,
                new RelationshipTypeFormViewModel { Name = "blocked" }));
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.EditAsync(world.Id, type.Id,
                new RelationshipTypeFormViewModel { Name = "blocked" }));
            await Assert.ThrowsAsync<ForbiddenException>(() => memberService.DeleteAsync(world.Id, type.Id));
        }
        Assert.Equal(1, await context.RelationshipTypes.CountAsync(item => item.Id == type.Id));
    }
}
