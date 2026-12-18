using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Publishing;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryTrashServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    private static EntryService Entries(ApplicationDbContext context, string id)
    {
        var user = TestData.CurrentUser(id);
        return new EntryService(context, user, new WorldAccessService(context, user));
    }

    private static EntryTrashService Trash(ApplicationDbContext context, string id)
    {
        var user = TestData.CurrentUser(id);
        return new EntryTrashService(context, user, new WorldAccessService(context, user));
    }

    [Fact]
    public async Task DeleteHidesAllDependentDataAndRestorePreservesItWithoutRepublishing()
    {
        int worldId, entryId, targetId;
        string slug;
        using (var setup = factory.CreateContext())
        {
            World world = TestData.AddUserWithWorld(setup, "owner");
            world.Visibility = WorldVisibility.Public;
            Entry entry = TestData.AddEntry(setup, world.Id, "owner", "Hidden");
            Entry target = TestData.AddEntry(setup, world.Id, "owner", "Visible");
            entry.IsPublished = target.IsPublished = true;
            target.Details = "See [[Hidden]].";
            var tag = new Tag { WorldId = world.Id, Name = "secret-tag" };
            var type = new RelationshipType { WorldId = world.Id, Name = "connected" };
            setup.Tags.Add(tag);
            setup.RelationshipTypes.Add(type);
            await setup.SaveChangesAsync();
            setup.EntryTags.Add(new EntryTag { WorldId = world.Id, EntryId = entry.Id, TagId = tag.Id });
            setup.Relationships.Add(new Relationship { WorldId = world.Id, SourceEntryId = target.Id, TargetEntryId = entry.Id, RelationshipTypeId = type.Id });
            setup.Notes.Add(new Note { EntryId = entry.Id, AuthorId = "owner", Title = "Note", Text = "Private note" });
            setup.Comments.Add(new Comment { EntryId = entry.Id, AuthorId = "owner", Text = "Private comment", CreatedOn = DateTime.UtcNow });
            setup.EntryRevisions.Add(new EntryRevision { EntryId = entry.Id, WorldId = world.Id, Name = entry.Name, Summary = entry.Summary, RecordedOn = DateTime.UtcNow });
            await setup.SaveChangesAsync();
            worldId = world.Id; entryId = entry.Id; targetId = target.Id; slug = world.Slug;
        }

        await using (var context = factory.CreateContext())
        {
            Assert.True(await Entries(context, "owner").DeleteAsync(entryId));
        }
        await using (var context = factory.CreateContext())
        {
            var service = Entries(context, "owner");
            Assert.Null(await service.GetDetailsAsync(entryId));
            Assert.True(await service.NameExistsInTypeAsync("Hidden", (await context.Entries.IgnoreQueryFilters().SingleAsync(e => e.Id == entryId)).EntryTypeId, worldId));
            Assert.Empty(await context.Notes.ToListAsync());
            Assert.Empty(await context.Comments.ToListAsync());
            Assert.Empty(await context.EntryRevisions.ToListAsync());
            Assert.Empty(await context.EntryTags.ToListAsync());
            Assert.Empty(await context.Relationships.ToListAsync());
            Assert.Equal(1, await context.Notes.IgnoreQueryFilters().CountAsync());
            Assert.Equal(1, await context.Comments.IgnoreQueryFilters().CountAsync());
            Assert.Equal(1, await context.EntryRevisions.IgnoreQueryFilters().CountAsync());
            Assert.Equal(1, await context.EntryTags.IgnoreQueryFilters().CountAsync());
            Assert.Equal(1, await context.Relationships.IgnoreQueryFilters().CountAsync());
            var publishing = new PublishingService(context, new ContentRenderer());
            Assert.Null(await publishing.GetEntryAsync(slug, null, entryId));
            Assert.Equal(1, (await publishing.GetEntriesAsync(slug, null, new PublicEntryQuery()))!.TotalCount);
            Assert.Empty((await publishing.GetTagsAsync(slug, null))!);
            Assert.Empty((await publishing.GetRelationshipsAsync(slug, null))!);
            var visible = (await publishing.GetEntryAsync(slug, null, targetId))!;
            Assert.Contains("Missing page: Hidden", visible.RenderedDetails);
            Assert.Equal(entryId, Assert.Single(await Trash(context, "owner").GetAsync(worldId)).Id);
            Assert.True(await Trash(context, "owner").RestoreAsync(worldId, entryId));
        }
        await using (var context = factory.CreateContext())
        {
            Entry restored = await context.Entries.SingleAsync(e => e.Id == entryId);
            Assert.False(restored.IsPublished);
            Assert.Null(restored.DeletedOn);
            Assert.Equal(1, await context.Notes.CountAsync());
            Assert.Equal(1, await context.Comments.CountAsync());
            Assert.Equal(1, await context.EntryRevisions.CountAsync());
            Assert.Equal(1, await context.EntryTags.CountAsync());
            Assert.Equal(1, await context.Relationships.CountAsync());
            Assert.Equal(new[] { "entry.deleted", "entry.restored" }, await context.ActivityLogEntries.OrderBy(e => e.Id).Select(e => e.Action).ToListAsync());
        }
    }

    [Fact]
    public async Task TrashRetainsTypeAndRelationshipConstraintsAndWorldDeletionRetainsDependencies()
    {
        int worldId, entryId, typeId, relationshipTypeId;
        await using (var setup = factory.CreateContext())
        {
            World world = TestData.AddUserWithWorld(setup, "owner");
            TestData.AddWorld(setup, "owner", "Other world");
            Entry entry = TestData.AddEntry(setup, world.Id, "owner", "Deleted");
            Entry other = TestData.AddEntry(setup, world.Id, "owner", "Other");
            var tag = new Tag { WorldId = world.Id, Name = "tag" };
            var relationshipType = new RelationshipType { WorldId = world.Id, Name = "linked" };
            setup.Tags.Add(tag);
            setup.RelationshipTypes.Add(relationshipType);
            await setup.SaveChangesAsync();
            setup.EntryTags.Add(new EntryTag { WorldId = world.Id, EntryId = entry.Id, TagId = tag.Id });
            setup.Relationships.Add(new Relationship { WorldId = world.Id, SourceEntryId = other.Id, TargetEntryId = entry.Id, RelationshipTypeId = relationshipType.Id });
            await setup.SaveChangesAsync();
            worldId = world.Id; entryId = entry.Id; typeId = entry.EntryTypeId; relationshipTypeId = relationshipType.Id;
        }
        await using (var context = factory.CreateContext())
        {
            Assert.True(await Entries(context, "owner").DeleteAsync(entryId));
            var user = TestData.CurrentUser("owner");
            var access = new WorldAccessService(context, user);
            Assert.False((await new WorldEntryTypeService(context, user, access).DeleteAsync(worldId, typeId)).Succeeded);
            Assert.False((await new WorldRelationshipTypeService(context, user, access).DeleteAsync(worldId, relationshipTypeId)).Succeeded);
            await new WorldService(context, user, access).DeleteAsync(worldId);
        }
        await using var verify = factory.CreateContext();
        Assert.Equal(2, await verify.Entries.IgnoreQueryFilters().CountAsync(entry => entry.WorldId == worldId));
        Assert.True(await verify.Relationships.IgnoreQueryFilters().AnyAsync(relationship => relationship.WorldId == worldId));
        Assert.True(await verify.EntryTags.IgnoreQueryFilters().AnyAsync(tag => tag.WorldId == worldId));
        Assert.False(await verify.Relationships.AnyAsync(relationship => relationship.WorldId == worldId));
    }

    [Fact]
    public async Task AdminWorldDeletionAlsoRetainsTrashedDependencies()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddWorld(context, "owner", "Other world");
        Entry entry = TestData.AddEntry(context, world.Id, "owner", "Deleted");
        Entry other = TestData.AddEntry(context, world.Id, "owner", "Other");
        var tag = new Tag { WorldId = world.Id, Name = "tag" };
        var type = new RelationshipType { WorldId = world.Id, Name = "linked" };
        context.Tags.Add(tag);
        context.RelationshipTypes.Add(type);
        await context.SaveChangesAsync();
        context.EntryTags.Add(new EntryTag { WorldId = world.Id, EntryId = entry.Id, TagId = tag.Id });
        context.Relationships.Add(new Relationship { WorldId = world.Id, SourceEntryId = other.Id, TargetEntryId = entry.Id, RelationshipTypeId = type.Id });
        await context.SaveChangesAsync();
        Assert.True(await Entries(context, "owner").DeleteAsync(entry.Id));
        Assert.True((await new AdminWorldService(context, TestData.CurrentUser("admin", true)).DeleteAsync(world.Id)).Succeeded);
        Assert.Equal(2, await context.Entries.IgnoreQueryFilters().CountAsync(candidate => candidate.WorldId == world.Id));
        Assert.True(await context.EntryTags.IgnoreQueryFilters().AnyAsync(candidate => candidate.WorldId == world.Id));
        Assert.True(await context.Relationships.IgnoreQueryFilters().AnyAsync(candidate => candidate.WorldId == world.Id));
        Assert.False(await context.Entries.AnyAsync(candidate => candidate.WorldId == world.Id));
    }

    [Fact]
    public async Task AuditFailureRollsBackRestore()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        Assert.True(await Entries(context, "owner").DeleteAsync(entry.Id));
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_restore BEFORE INSERT ON ActivityLogEntries WHEN NEW.Action = 'entry.restored' BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => Trash(context, "owner").RestoreAsync(world.Id, entry.Id));
        context.ChangeTracker.Clear();
        Assert.NotNull((await context.Entries.IgnoreQueryFilters().SingleAsync()).DeletedOn);
        Assert.Single(await context.ActivityLogEntries.ToListAsync());
    }

    [Fact]
    public async Task TrashRequiresCurrentAuthorMembershipAndWorldMatch()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "outsider");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        Assert.True(await Entries(context, "owner").DeleteAsync(entry.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => Trash(context, "reader").GetAsync(world.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => Trash(context, "reader").RestoreAsync(world.Id, entry.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => Trash(context, "outsider").GetAsync(world.Id));
        World other = TestData.AddWorld(context, "owner", "Other world");
        Assert.False(await Trash(context, "owner").RestoreAsync(other.Id, entry.Id));
        Assert.Equal(1, await context.Entries.IgnoreQueryFilters().CountAsync(e => e.DeletedOn != null));
    }
}
