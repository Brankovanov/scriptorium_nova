using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static WorldService CreateService(ApplicationDbContext context, string userId)
    {
        var currentUser = TestData.CurrentUser(userId);

        return new WorldService(context, currentUser, new WorldAccessService(context, currentUser));
    }

    private static WorldFormViewModel Form(string name = "The Ashen Marches") =>
        new() { Name = name, Description = "A test world." };

    [Fact]
    public async Task CreateAsync_CreatesWorldWithOwnerMembership()
    {
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "user-1");
        }

        int worldId;
        await using (ApplicationDbContext context = factory.CreateContext())
        {
            worldId = await CreateService(context, "user-1").CreateAsync(Form());
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        World world = await verify.Worlds.Include(w => w.Members).SingleAsync(w => w.Id == worldId);

        Assert.Equal("user-1", world.OwnerId);
        Assert.Equal("the-ashen-marches", world.Slug);
        Assert.Equal(WorldVisibility.Private, world.Visibility);
        WorldMember member = Assert.Single(world.Members);
        Assert.Equal("user-1", member.UserId);
        Assert.Equal(WorldRole.Owner, member.Role);
        Assert.Equal(new[] { "Artifact", "Character", "Event", "Faction", "Location" },
            await verify.EntryTypes.Where(type => type.WorldId == worldId)
                .OrderBy(type => type.Name).Select(type => type.Name).ToArrayAsync());
        Assert.Equal(new[] { "based in", "member of" },
            await verify.RelationshipTypes.Where(type => type.WorldId == worldId)
                .OrderBy(type => type.Name).Select(type => type.Name).ToArrayAsync());
    }

    [Fact]
    public async Task CreateAsync_AssignsUniqueSlugWhenWorldNamesMatch()
    {
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner-1");
            TestData.AddUser(setup, "owner-2");
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            await CreateService(context, "owner-1").CreateAsync(Form("The Ashen Marches"));
            await CreateService(context, "owner-2").CreateAsync(Form("The Ashen Marches"));
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        Assert.Equal(
            new[] { "the-ashen-marches", "the-ashen-marches-2" },
            await verify.Worlds.OrderBy(world => world.Id).Select(world => world.Slug).ToArrayAsync());
    }

    [Fact]
    public async Task GetMineAsync_ReturnsOnlyWorldsTheUserBelongsTo()
    {
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "a");
            TestData.AddUser(setup, "b");
            TestData.AddUser(setup, "c");
            TestData.AddWorld(setup, "a", "A world");
            World shared = TestData.AddWorld(setup, "b", "B world");
            TestData.AddMember(setup, shared.Id, "a", WorldRole.Reader);
        }

        await using ApplicationDbContext context = factory.CreateContext();

        List<WorldListItemViewModel> forA = (await CreateService(context, "a").GetMineAsync()).ToList();
        List<WorldListItemViewModel> forC = (await CreateService(context, "c").GetMineAsync()).ToList();

        Assert.Equal(new[] { "A world", "B world" }, forA.Select(w => w.Name));
        Assert.Equal(WorldRole.Reader, forA.Single(w => w.Name == "B world").Role);
        Assert.Empty(forC);
    }

    [Fact]
    public async Task GetDetailsAsync_NonMember_ThrowsNotFound()
    {
        int worldId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            TestData.AddUser(setup, "outsider");
            worldId = TestData.AddWorld(setup, "owner").Id;
        }

        await using ApplicationDbContext context = factory.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context, "outsider").GetDetailsAsync(worldId));
    }

    [Fact]
    public async Task GetDetailsAsync_ShowsBoundedWorldContentsAndFullCount()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner", "Visible world");
        World other = TestData.AddWorld(context, "owner", "Other world");
        for (int i = 0; i < Paging.DefaultPageSize + 2; i++)
        {
            TestData.AddEntry(context, world.Id, "owner", $"Entry {i:D2}");
        }
        TestData.AddEntry(context, other.Id, "owner", "Not in this world");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);

        WorldDetailsViewModel result = await CreateService(context, "reader").GetDetailsAsync(world.Id);

        Assert.Equal(Paging.DefaultPageSize + 2, result.EntryCount);
        Assert.Equal(Paging.DefaultPageSize, result.Entries.Count());
        Assert.Equal("Entry 00", result.Entries.First().Name);
        Assert.All(result.Entries, entry =>
        {
            Assert.Equal(world.Id, entry.WorldId);
            Assert.Equal(world.Name, entry.WorldName);
            Assert.NotEmpty(entry.EntryTypeName);
        });
        Assert.Equal(WorldRole.Reader, result.Role);
        Assert.False(result.CanManage);
        Assert.Equal(5, result.EntryTypeCounts.Count);
        Assert.Equal(5, result.RecentEdits.Count);
        Assert.All(result.RecentEdits, entry => Assert.StartsWith("Entry ", entry.Name));
        Assert.Empty(result.TagCloud);
    }

    [Fact]
    public async Task GetDetailsAsync_DashboardSummariesAreScopedToTheSelectedWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner", "Visible world");
        World otherWorld = TestData.AddWorld(context, "owner", "Other world");
        int factionTypeId = context.EntryTypes.Single(type => type.WorldId == world.Id && type.Name == "Faction").Id;
        int locationTypeId = context.EntryTypes.Single(type => type.WorldId == world.Id && type.Name == "Location").Id;
        DateTime now = DateTime.UtcNow;
        Entry first = new()
        {
            Name = "First", Summary = "A test summary.", EntryTypeId = factionTypeId,
            WorldId = world.Id, CreatedById = "owner", CreatedOn = now.AddDays(-3), ModifiedOn = now.AddDays(-2)
        };
        Entry second = new()
        {
            Name = "Second", Summary = "A test summary.", EntryTypeId = factionTypeId,
            WorldId = world.Id, CreatedById = "owner", CreatedOn = now.AddDays(-4), ModifiedOn = now.AddDays(-1)
        };
        Entry third = new()
        {
            Name = "Third", Summary = "A test summary.", EntryTypeId = locationTypeId,
            WorldId = world.Id, CreatedById = "owner", CreatedOn = now.AddDays(-5)
        };
        Entry otherEntry = new()
        {
            Name = "Other world entry", Summary = "A test summary.",
            EntryTypeId = context.EntryTypes.Single(type => type.WorldId == otherWorld.Id && type.Name == "Faction").Id,
            WorldId = otherWorld.Id, CreatedById = "owner", CreatedOn = now
        };
        context.Entries.AddRange(first, second, third, otherEntry);
        context.SaveChanges();

        Tag sharedTag = new() { WorldId = world.Id, Name = "Ancient" };
        Tag otherTag = new() { WorldId = otherWorld.Id, Name = "Private" };
        context.Tags.AddRange(sharedTag, otherTag);
        context.SaveChanges();
        context.EntryTags.AddRange(
            new EntryTag { EntryId = first.Id, TagId = sharedTag.Id, WorldId = world.Id },
            new EntryTag { EntryId = second.Id, TagId = sharedTag.Id, WorldId = world.Id },
            new EntryTag { EntryId = otherEntry.Id, TagId = otherTag.Id, WorldId = otherWorld.Id });
        context.SaveChanges();

        WorldDetailsViewModel result = await CreateService(context, "owner").GetDetailsAsync(world.Id);

        Assert.Equal(2, result.EntryTypeCounts.Single(type => type.Name == "Faction").EntryCount);
        Assert.Equal(1, result.EntryTypeCounts.Single(type => type.Name == "Location").EntryCount);
        Assert.All(result.EntryTypeCounts.Where(type => type.Name is not "Faction" and not "Location"),
            type => Assert.Equal(0, type.EntryCount));
        Assert.Equal(new[] { "Second", "First", "Third" }, result.RecentEdits.Select(entry => entry.Name));
        Assert.Equal(now.AddDays(-1), result.RecentEdits.First().LastModifiedOn);
        WorldTagCloudItemViewModel tag = Assert.Single(result.TagCloud);
        Assert.Equal("Ancient", tag.Name);
        Assert.Equal(2, tag.EntryCount);
    }

    [Fact]
    public async Task EditAsync_Reader_ThrowsForbidden()
    {
        int worldId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            TestData.AddUser(setup, "reader");
            worldId = TestData.AddWorld(setup, "owner").Id;
            TestData.AddMember(setup, worldId, "reader", WorldRole.Reader);
        }

        await using ApplicationDbContext context = factory.CreateContext();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService(context, "reader").EditAsync(worldId, Form("Hijacked")));
    }

    [Fact]
    public async Task EditAsync_Owner_UpdatesNameAndModifiedOn()
    {
        int worldId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            worldId = TestData.AddWorld(setup, "owner").Id;
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            await CreateService(context, "owner").EditAsync(worldId, Form("Renamed world"));
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        World world = await verify.Worlds.SingleAsync(w => w.Id == worldId);

        Assert.Equal("Renamed world", world.Name);
        Assert.NotNull(world.ModifiedOn);
    }

    [Fact]
    public async Task DeleteAsync_Owner_HidesWorldMembersAndEntries()
    {
        int worldId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World world = TestData.AddWorld(setup, "owner");
            worldId = world.Id;
            TestData.AddWorld(setup, "owner", "Another world");
            Entry first = TestData.AddEntry(setup, worldId, "owner", "First entry");
            Entry second = TestData.AddEntry(setup, worldId, "owner", "Second entry");
            RelationshipType relationshipType = new() { WorldId = worldId, Name = "related to" };
            setup.RelationshipTypes.Add(relationshipType);
            setup.SaveChanges();
            setup.Relationships.Add(new Relationship
            {
                SourceEntryId = first.Id,
                TargetEntryId = second.Id,
                RelationshipTypeId = relationshipType.Id,
                WorldId = worldId
            });
            setup.SaveChanges();
            Tag tag = new() { WorldId = worldId, Name = "world-tag" };
            setup.Tags.Add(tag);
            setup.SaveChanges();
            setup.EntryTags.Add(new EntryTag { EntryId = first.Id, TagId = tag.Id, WorldId = worldId });
            setup.SaveChanges();
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            await CreateService(context, "owner").DeleteAsync(worldId);
        }

        await using ApplicationDbContext verify = factory.CreateContext();

        Assert.False(await verify.Worlds.AnyAsync(world => world.Id == worldId));
        Assert.False(await verify.WorldMembers.AnyAsync(member => member.WorldId == worldId));
        Assert.True(await verify.Worlds.IgnoreQueryFilters().AnyAsync(world => world.Id == worldId && world.DeletedOn != null));
        Assert.Equal(2, await verify.Entries.IgnoreQueryFilters().CountAsync(entry => entry.WorldId == worldId));
        Assert.False(await verify.Entries.AnyAsync());
        Assert.False(await verify.Relationships.AnyAsync());
        Assert.False(await verify.RelationshipTypes.AnyAsync());
        Assert.False(await verify.Tags.AnyAsync());
        Assert.False(await verify.EntryTags.AnyAsync());
        ActivityLogEntry log = Assert.Single(await verify.ActivityLogEntries.ToListAsync());
        Assert.Equal(("world.deleted", worldId, "owner"), (log.Action, log.WorldId, log.ActorId));
    }

    [Fact]
    public async Task DeleteAsync_Author_ThrowsForbiddenAndKeepsWorld()
    {
        int worldId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            TestData.AddUser(setup, "author");
            worldId = TestData.AddWorld(setup, "owner").Id;
            TestData.AddMember(setup, worldId, "author", WorldRole.Author);
        }

        await using ApplicationDbContext context = factory.CreateContext();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService(context, "author").DeleteAsync(worldId));

        Assert.True(await context.Worlds.AnyAsync(w => w.Id == worldId));
    }
}