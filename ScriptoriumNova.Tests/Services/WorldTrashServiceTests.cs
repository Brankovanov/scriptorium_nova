using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Publishing;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldTrashServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    private static WorldService Worlds(ApplicationDbContext context, string id)
    {
        var user = TestData.CurrentUser(id);
        return new WorldService(context, user, new WorldAccessService(context, user));
    }

    [Fact]
    public async Task WorldTrash_HidesContentsAndRestoresPrivatelyWithEntryTrashIntact()
    {
        int worldId, entryId, trashedEntryId;
        string slug;
        await using (var setup = factory.CreateContext())
        {
            World world = TestData.AddUserWithWorld(setup, "owner");
            TestData.AddWorld(setup, "owner", "Other world");
            TestData.AddUser(setup, "reader");
            TestData.AddUser(setup, "invitee");
            TestData.AddMember(setup, world.Id, "reader", WorldRole.Reader);
            Entry entry = TestData.AddEntry(setup, world.Id, "owner", "Published entry");
            Entry trashed = TestData.AddEntry(setup, world.Id, "owner", "Trashed entry");
            entry.IsPublished = true;
            trashed.DeletedOn = DateTime.UtcNow;
            world.Visibility = WorldVisibility.Public;
            setup.WorldInvitations.Add(new WorldInvitation { WorldId = world.Id, RecipientId = "invitee", Role = WorldRole.Reader });
            setup.Notes.Add(new Note { EntryId = entry.Id, AuthorId = "owner", Title = "Note", Text = "Private note" });
            await setup.SaveChangesAsync();
            worldId = world.Id; entryId = entry.Id; trashedEntryId = trashed.Id; slug = world.Slug;
        }

        await using (var context = factory.CreateContext())
        {
            await Worlds(context, "owner").DeleteAsync(worldId);
        }
        await using (var context = factory.CreateContext())
        {
            Assert.False(await context.Worlds.AnyAsync(world => world.Id == worldId));
            Assert.Empty(await context.Entries.Where(entry => entry.WorldId == worldId).ToListAsync());
            Assert.Empty(await context.WorldMembers.Where(member => member.WorldId == worldId).ToListAsync());
            Assert.Empty(await context.WorldInvitations.Where(invitation => invitation.WorldId == worldId).ToListAsync());
            Assert.Empty(await context.EntryTypes.Where(type => type.WorldId == worldId).ToListAsync());
            Assert.Empty(await context.Notes.ToListAsync());
            await Assert.ThrowsAsync<NotFoundException>(() => new WorldAccessService(context, TestData.CurrentUser("reader")).RequireRoleAsync(worldId, WorldRole.Reader));
            var publishing = new PublishingService(context, new ContentRenderer());
            Assert.Null(await publishing.GetWorldAsync(slug, null));
            Assert.Null(await publishing.GetEntryAsync(slug, null, entryId));
            Assert.DoesNotContain(await publishing.GetGalleryAsync(), item => item.Slug == slug);
            var readerTrash = new WorldTrashService(context, TestData.CurrentUser("reader"));
            Assert.Empty(await readerTrash.GetMineAsync());
            Assert.False(await readerTrash.RestoreAsync(worldId));
            var ownerTrash = new WorldTrashService(context, TestData.CurrentUser("owner"));
            Assert.Equal(worldId, Assert.Single(await ownerTrash.GetMineAsync()).Id);
            Assert.True(await ownerTrash.RestoreAsync(worldId));
        }
        await using (var context = factory.CreateContext())
        {
            World world = await context.Worlds.SingleAsync(item => item.Id == worldId);
            Assert.Equal(WorldVisibility.Private, world.Visibility);
            Assert.Null(world.ShareToken);
            Assert.True((await context.Entries.SingleAsync(item => item.Id == entryId)).IsPublished);
            Assert.False(await context.Entries.AnyAsync(item => item.Id == trashedEntryId));
            Assert.NotNull((await context.Entries.IgnoreQueryFilters().SingleAsync(item => item.Id == trashedEntryId)).DeletedOn);
            Assert.Single(await context.Notes.ToListAsync());
            Assert.Equal(2, await context.WorldMembers.CountAsync(item => item.WorldId == worldId));
            Assert.Single(await context.WorldInvitations.ToListAsync());
            Assert.Equal(new[] { "world.deleted", "world.restored" }, await context.ActivityLogEntries.OrderBy(item => item.Id).Select(item => item.Action).ToListAsync());
            Assert.Null(await new PublishingService(context, new ContentRenderer()).GetWorldAsync(slug, null));
        }
    }

    [Fact]
    public async Task LastWorldCannotBeDeletedAndAuditFailureRollsBackRestore()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        await Assert.ThrowsAsync<InvalidWorldSettingsException>(() => Worlds(context, "owner").DeleteAsync(world.Id));
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
        TestData.AddWorld(context, "owner", "Other world");
        await Worlds(context, "owner").DeleteAsync(world.Id);
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_world_restore BEFORE INSERT ON ActivityLogEntries WHEN NEW.Action = 'world.restored' BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => new WorldTrashService(context, TestData.CurrentUser("owner")).RestoreAsync(world.Id));
        context.ChangeTracker.Clear();
        Assert.NotNull((await context.Worlds.IgnoreQueryFilters().SingleAsync(item => item.Id == world.Id)).DeletedOn);
        Assert.Single(await context.ActivityLogEntries.ToListAsync());
    }

    [Fact]
    public async Task RestoreConflict_ReturnsDomainConflictAndDoesNotRecordRestore()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddWorld(context, "owner", "Other world");
        await Worlds(context, "owner").DeleteAsync(world.Id);
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_world_update BEFORE UPDATE ON Worlds BEGIN SELECT RAISE(IGNORE); END;");

        await Assert.ThrowsAsync<WorldConcurrencyException>(() => new WorldTrashService(context, TestData.CurrentUser("owner")).RestoreAsync(world.Id));

        context.ChangeTracker.Clear();
        Assert.NotNull((await context.Worlds.IgnoreQueryFilters().SingleAsync(item => item.Id == world.Id)).DeletedOn);
        Assert.Equal(new[] { "world.deleted" }, await context.ActivityLogEntries.Select(item => item.Action).ToListAsync());
    }
}
