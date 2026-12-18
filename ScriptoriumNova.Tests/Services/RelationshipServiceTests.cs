using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class RelationshipServiceTests : IDisposable
{
    private const string OwnerId = "relationship-owner";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static RelationshipService CreateService(ApplicationDbContext context, string userId = OwnerId)
    {
        var user = TestData.CurrentUser(userId);
        return new RelationshipService(context, user, new WorldAccessService(context, user));
    }

    private static RelationshipType AddRelationshipType(
        ApplicationDbContext context,
        int worldId,
        string name = "based in",
        string? inverseName = "base of",
        int? sourceEntryTypeId = null,
        int? targetEntryTypeId = null)
    {
        RelationshipType type = new() { WorldId = worldId, Name = name, InverseName = inverseName };
        context.RelationshipTypes.Add(type);
        context.SaveChanges();

        if (sourceEntryTypeId.HasValue)
        {
            context.RelationshipTypeSourceEntryTypes.Add(new RelationshipTypeSourceEntryType
            {
                RelationshipTypeId = type.Id,
                EntryTypeId = sourceEntryTypeId.Value,
                WorldId = worldId
            });
        }

        if (targetEntryTypeId.HasValue)
        {
            context.RelationshipTypeTargetEntryTypes.Add(new RelationshipTypeTargetEntryType
            {
                RelationshipTypeId = type.Id,
                EntryTypeId = targetEntryTypeId.Value,
                WorldId = worldId
            });
        }

        context.SaveChanges();
        return type;
    }

    [Fact]
    public async Task AddAsync_CreatesRelationshipWhenTypesAreAllowed()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        EntryType faction = world.EntryTypes.Single(type => type.Name == "Faction");
        EntryType location = world.EntryTypes.Single(type => type.Name == "Location");
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "The Guild", faction.Id);
        Entry target = TestData.AddEntry(context, world.Id, OwnerId, "North Harbor", location.Id);
        RelationshipType type = AddRelationshipType(context, world.Id,
            sourceEntryTypeId: faction.Id, targetEntryTypeId: location.Id);

        int id = await CreateService(context).AddAsync(source.Id, target.Id, type.Id);

        Relationship relationship = await context.Relationships.SingleAsync(item => item.Id == id);
        Assert.Equal(source.Id, relationship.SourceEntryId);
        Assert.Equal(target.Id, relationship.TargetEntryId);
        Assert.Equal(world.Id, relationship.WorldId);
    }

    [Fact]
    public async Task AddAsync_EmptyAllowedTypeSetsAllowAnyEntryType()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "A faction");
        Entry target = TestData.AddEntry(context, world.Id, OwnerId, "A location",
            world.EntryTypes.Single(type => type.Name == "Location").Id);
        RelationshipType type = AddRelationshipType(context, world.Id);

        int id = await CreateService(context).AddAsync(source.Id, target.Id, type.Id);

        Assert.True(await context.Relationships.AnyAsync(item => item.Id == id));
    }

    [Fact]
    public async Task AddAsync_RejectsSelfLinksAndDuplicates()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "A faction");
        Entry target = TestData.AddEntry(context, world.Id, OwnerId, "Another faction");
        RelationshipType type = AddRelationshipType(context, world.Id);
        RelationshipService service = CreateService(context);

        await Assert.ThrowsAsync<InvalidRelationshipException>(() => service.AddAsync(source.Id, source.Id, type.Id));
        await service.AddAsync(source.Id, target.Id, type.Id);
        await Assert.ThrowsAsync<InvalidRelationshipException>(() => service.AddAsync(source.Id, target.Id, type.Id));

        Assert.Single(await context.Relationships.ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddAsync_RejectsEntryTypesOutsideConfiguredAllowList(bool sourceMismatch)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        EntryType faction = world.EntryTypes.Single(type => type.Name == "Faction");
        EntryType location = world.EntryTypes.Single(type => type.Name == "Location");
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "A faction",
            sourceMismatch ? location.Id : faction.Id);
        Entry target = TestData.AddEntry(context, world.Id, OwnerId, "A location",
            sourceMismatch ? location.Id : faction.Id);
        RelationshipType type = AddRelationshipType(context, world.Id,
            sourceEntryTypeId: faction.Id, targetEntryTypeId: location.Id);

        await Assert.ThrowsAsync<InvalidRelationshipException>(() =>
            CreateService(context).AddAsync(source.Id, target.Id, type.Id));
        Assert.Empty(await context.Relationships.ToListAsync());
    }

    [Fact]
    public async Task AddAsync_RejectsCrossWorldTargetsAndRelationshipTypesAsNotFound()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId, "First world");
        World otherWorld = TestData.AddWorld(context, OwnerId, "Other world");
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "A faction");
        Entry target = TestData.AddEntry(context, otherWorld.Id, OwnerId, "A foreign entry");
        Entry localTarget = TestData.AddEntry(context, world.Id, OwnerId, "A local entry");
        RelationshipType type = AddRelationshipType(context, world.Id);
        RelationshipType foreignType = AddRelationshipType(context, otherWorld.Id, "member of", "has member");
        RelationshipService service = CreateService(context);

        await Assert.ThrowsAsync<NotFoundException>(() => service.AddAsync(source.Id, target.Id, type.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => service.AddAsync(source.Id, localTarget.Id, foreignType.Id));
        Assert.Empty(await context.Relationships.ToListAsync());
    }

    [Fact]
    public async Task AddAsync_ReaderCannotCreateRelationship()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "A faction");
        Entry target = TestData.AddEntry(context, world.Id, OwnerId, "Another faction");
        RelationshipType type = AddRelationshipType(context, world.Id);
        TestData.AddUser(context, "relationship-reader");
        TestData.AddMember(context, world.Id, "relationship-reader", WorldRole.Reader);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            CreateService(context, "relationship-reader").AddAsync(source.Id, target.Id, type.Id));
        Assert.Empty(await context.Relationships.ToListAsync());
    }

    [Fact]
    public async Task GetForEntryAsync_ReturnsOutgoingAndIncomingWithInverseName()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        Entry first = TestData.AddEntry(context, world.Id, OwnerId, "First");
        Entry second = TestData.AddEntry(context, world.Id, OwnerId, "Second");
        Entry third = TestData.AddEntry(context, world.Id, OwnerId, "Third");
        RelationshipType type = AddRelationshipType(context, world.Id);
        await CreateService(context).AddAsync(first.Id, second.Id, type.Id);
        await CreateService(context).AddAsync(third.Id, first.Id, type.Id);

        IReadOnlyList<EntryRelationshipViewModel> result = await CreateService(context).GetForEntryAsync(first.Id);

        Assert.Equal(2, result.Count);
        EntryRelationshipViewModel outgoing = Assert.Single(result, item => item.IsOutgoing);
        Assert.Equal(second.Id, outgoing.RelatedEntryId);
        Assert.Equal("based in", outgoing.RelationshipTypeName);
        EntryRelationshipViewModel incoming = Assert.Single(result, item => !item.IsOutgoing);
        Assert.Equal(third.Id, incoming.RelatedEntryId);
        Assert.Equal("base of", incoming.RelationshipTypeName);
    }

    [Fact]
    public async Task GetAddOptionsAsync_OnlyReturnsAllowedTypesAndSameWorldTargets()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        EntryType faction = world.EntryTypes.Single(type => type.Name == "Faction");
        EntryType location = world.EntryTypes.Single(type => type.Name == "Location");
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "Guild", faction.Id);
        Entry existingTarget = TestData.AddEntry(context, world.Id, OwnerId, "Old Harbor", location.Id);
        Entry validTarget = TestData.AddEntry(context, world.Id, OwnerId, "New Harbor", location.Id);
        TestData.AddEntry(context, world.Id, OwnerId, "Other faction", faction.Id);
        RelationshipType validType = AddRelationshipType(context, world.Id, "based in", "base of",
            faction.Id, location.Id);
        AddRelationshipType(context, world.Id, "member of", "has member", location.Id, faction.Id);
        RelationshipService service = CreateService(context);
        await service.AddAsync(source.Id, existingTarget.Id, validType.Id);

        IReadOnlyList<EntryRelationshipTypeOptionViewModel> options =
            await service.GetAddOptionsAsync(source.Id);

        EntryRelationshipTypeOptionViewModel option = Assert.Single(options);
        Assert.Equal(validType.Id, option.Id);
        Assert.Equal(validTarget.Id, Assert.Single(option.Targets).Id);
    }

    [Fact]
    public async Task GetForEntryAsync_NonMemberGetsNoRelationships()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        Entry entry = TestData.AddEntry(context, world.Id, OwnerId);
        TestData.AddUser(context, "relationship-outsider");

        Assert.Empty(await CreateService(context, "relationship-outsider").GetForEntryAsync(entry.Id));
    }

    [Fact]
    public async Task RemoveAsync_RequiresWriterAndDeletesRelationship()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, OwnerId);
        Entry source = TestData.AddEntry(context, world.Id, OwnerId, "Source");
        Entry target = TestData.AddEntry(context, world.Id, OwnerId, "Target");
        RelationshipType type = AddRelationshipType(context, world.Id);
        int id = await CreateService(context).AddAsync(source.Id, target.Id, type.Id);
        TestData.AddUser(context, "relationship-reader");
        TestData.AddMember(context, world.Id, "relationship-reader", WorldRole.Reader);

        await Assert.ThrowsAsync<ForbiddenException>(() => CreateService(context, "relationship-reader").RemoveAsync(id));
        Assert.True(await CreateService(context).RemoveAsync(id));
        Assert.False(await context.Relationships.AnyAsync(item => item.Id == id));
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal(("relationship.deleted", world.Id, OwnerId), (log.Action, log.WorldId, log.ActorId));
    }
}
