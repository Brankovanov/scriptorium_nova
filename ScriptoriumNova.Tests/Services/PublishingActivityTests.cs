using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class PublishingActivityTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task PublishingChangesAreLoggedWithTheirMutations()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        var user = TestData.CurrentUser("owner");
        var access = new WorldAccessService(context, user);
        var worlds = new WorldService(context, user, access);
        await worlds.EditAsync(world.Id, new WorldFormViewModel { Name = world.Name, Visibility = WorldVisibility.Public });
        var entries = new EntryService(context, user, access);
        int id = await entries.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id, EntryTypeId = world.EntryTypes.First().Id,
            Name = "Published", Summary = "Published summary", IsPublished = true
        });
        Entry entry = await context.Entries.SingleAsync(item => item.Id == id);
        Assert.True(await entries.EditAsync(id, new EntryFormViewModel
        {
            WorldId = world.Id, EntryTypeId = entry.EntryTypeId,
            Name = entry.Name, Summary = entry.Summary, RowVersion = entry.RowVersion, IsPublished = false
        }));
        int revisionId = (await context.EntryRevisions.FirstAsync(item => item.EntryId == id)).Id;
        Assert.True(await entries.RestoreRevisionAsync(id, revisionId));
        Assert.Equal(new[] { "world.publishing_settings_changed", "entry.publication_changed", "entry.publication_changed", "entry.revision_restored" },
            await context.ActivityLogEntries.OrderBy(item => item.Id).Select(item => item.Action).ToListAsync());
    }

    [Fact]
    public async Task PublishingAuditFailureRollsBackWorldSettings()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_publishing BEFORE INSERT ON ActivityLogEntries WHEN NEW.Action = 'world.publishing_settings_changed' BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
        var user = TestData.CurrentUser("owner");
        var service = new WorldService(context, user, new WorldAccessService(context, user));
        await Assert.ThrowsAsync<DbUpdateException>(() => service.EditAsync(world.Id, new WorldFormViewModel { Name = world.Name, Visibility = WorldVisibility.Public }));
        context.ChangeTracker.Clear();
        Assert.Equal(WorldVisibility.Private, (await context.Worlds.SingleAsync()).Visibility);
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
    }
}
