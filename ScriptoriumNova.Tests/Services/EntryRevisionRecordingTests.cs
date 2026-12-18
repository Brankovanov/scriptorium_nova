using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryRevisionRecordingTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task CreateAndEdit_RecordSnapshotsWithAuthorAndNote()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        int typeId = world.EntryTypes.Single(type => type.Name == "Faction").Id;
        ICurrentUserService user = TestData.CurrentUser("owner");
        EntryService service = new(context, user, new WorldAccessService(context, user));
        EntryFormViewModel form = new()
        {
            WorldId = world.Id, EntryTypeId = typeId, Name = " First entry ",
            Summary = " Initial summary ", Details = " Initial details ",
            ChangeNote = " Created ", TagInput = "magic"
        };
        DateTime before = DateTime.UtcNow;
        int entryId = await service.CreateAsync(form);
        form.Name = " Updated entry ";
        form.Summary = " Updated summary ";
        form.Details = " Updated details ";
        form.Status = EntryStatus.Canon;
        form.ChangeNote = " Edited ";
        form.RowVersion = (await service.GetForEditAsync(entryId))!.RowVersion;
        Assert.True(await service.EditAsync(entryId, form));
        context.ChangeTracker.Clear();

        List<EntryRevision> revisions = await context.EntryRevisions.OrderBy(revision => revision.Id).ToListAsync();
        Assert.Equal(2, revisions.Count);
        Assert.Equal(("First entry", "Initial summary", "Initial details", EntryStatus.Draft, "Created"),
            (revisions[0].Name, revisions[0].Summary, revisions[0].Details, revisions[0].Status, revisions[0].ChangeNote));
        Assert.Equal(("Updated entry", "Updated summary", "Updated details", EntryStatus.Canon, "Edited"),
            (revisions[1].Name, revisions[1].Summary, revisions[1].Details, revisions[1].Status, revisions[1].ChangeNote));
        Assert.All(revisions, revision =>
        {
            Assert.Equal(entryId, revision.EntryId);
            Assert.Equal(world.Id, revision.WorldId);
            Assert.Equal("owner", revision.AuthorId);
            Assert.False(revision.IsBaseline);
            Assert.InRange(revision.RecordedOn, before, DateTime.UtcNow);
        });
    }

    [Fact]
    public async Task Edit_RecordsActualAuthorAndDestinationWorldAndDeniesReaders()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, "owner");
        TestData.AddUser(context, "author");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "outsider");
        World source = TestData.AddWorld(context, "owner", "Source world");
        World destination = TestData.AddWorld(context, "owner", "Destination world");
        TestData.AddMember(context, source.Id, "author", WorldRole.Author);
        TestData.AddMember(context, destination.Id, "author", WorldRole.Author);
        TestData.AddMember(context, source.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, source.Id, "owner", "Original entry");
        int entryId = entry.Id;
        ICurrentUserService author = TestData.CurrentUser("author");
        EntryService service = new(context, author, new WorldAccessService(context, author));
        EntryFormViewModel form = new()
        {
            WorldId = destination.Id, EntryTypeId = destination.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Moved entry", Summary = "Moved summary", ChangeNote = " "
        };
        form.RowVersion = (await service.GetForEditAsync(entryId))!.RowVersion;
        Assert.True(await service.EditAsync(entryId, form));
        EntryRevision revision = await context.EntryRevisions.SingleAsync();
        Assert.Equal(destination.Id, revision.WorldId);
        Assert.Equal("author", revision.AuthorId);
        Assert.Null(revision.ChangeNote);

        foreach (string userId in new[] { "reader", "outsider" })
        {
            ICurrentUserService user = TestData.CurrentUser(userId);
            EntryService restricted = new(context, user, new WorldAccessService(context, user));
            Assert.False(await restricted.EditAsync(entryId, form));
        }
        Assert.Single(await context.EntryRevisions.ToListAsync());
    }

    [Fact]
    public async Task CreateAndEdit_RollBackWhenRevisionInsertFails()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        int typeId = world.EntryTypes.Single(type => type.Name == "Faction").Id;
        ICurrentUserService user = TestData.CurrentUser("owner");
        EntryService service = new(context, user, new WorldAccessService(context, user));
        EntryFormViewModel form = new()
        {
            WorldId = world.Id, EntryTypeId = typeId, Name = "Original entry",
            Summary = "Original summary", TagInput = "oldtag"
        };
        int entryId = await service.CreateAsync(form);
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_revision BEFORE INSERT ON EntryRevisions BEGIN SELECT RAISE(ABORT, 'revision failed'); END;");
        form.Name = "Updated entry";
        form.TagInput = "newtag";
        form.RowVersion = (await service.GetForEditAsync(entryId))!.RowVersion;
        await Assert.ThrowsAsync<DbUpdateException>(() => service.EditAsync(entryId, form));
        context.ChangeTracker.Clear();
        Assert.Equal("Original entry", (await context.Entries.SingleAsync()).Name);
        Assert.Equal("oldtag", (await context.EntryTags.Include(link => link.Tag).SingleAsync()).Tag.Name);
        Assert.Single(await context.EntryRevisions.ToListAsync());

        form.Name = "Another entry";
        await Assert.ThrowsAsync<DbUpdateException>(() => service.CreateAsync(form));
        context.ChangeTracker.Clear();
        Assert.Equal(entryId, (await context.Entries.SingleAsync()).Id);
        Assert.Equal("oldtag", (await context.Tags.SingleAsync()).Name);
        Assert.Single(await context.EntryRevisions.ToListAsync());
    }

    [Fact]
    public async Task HistoryCompareAndRestore_ExposeSnapshotsAndRecordRestoreAsNewRevision()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        ICurrentUserService user = TestData.CurrentUser("owner");
        EntryService service = new(context, user, new WorldAccessService(context, user));
        EntryFormViewModel form = new()
        {
            WorldId = world.Id, EntryTypeId = world.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Original entry", Summary = "Original summary", Details = "Original details"
        };
        int entryId = await service.CreateAsync(form);
        int originalRevisionId = await context.EntryRevisions.Select(revision => revision.Id).SingleAsync();
        form.Name = "Changed entry";
        form.Summary = "Changed summary";
        form.Details = "Changed details";
        form.Status = EntryStatus.Canon;
        form.RowVersion = (await service.GetForEditAsync(entryId))!.RowVersion;
        Assert.True(await service.EditAsync(entryId, form));

        EntryRevisionHistoryViewModel history = (await service.GetRevisionHistoryAsync(entryId))!;
        Assert.Equal(2, history.Revisions.Count);
        Assert.Equal("Changed entry", history.Revisions[0].Name);
        Assert.Equal("User owner", history.Revisions[0].AuthorName);
        EntryRevisionCompareViewModel comparison = (await service.CompareRevisionAsync(entryId, originalRevisionId))!;
        Assert.Equal("Original entry", comparison.Revision.Name);
        Assert.Equal("Changed entry", comparison.CurrentName);
        Assert.Equal("Original details", comparison.Revision.Details);
        Assert.Equal("Changed details", comparison.CurrentDetails);

        Assert.True(await service.RestoreRevisionAsync(entryId, originalRevisionId));
        context.ChangeTracker.Clear();
        Entry restored = await context.Entries.SingleAsync();
        Assert.Equal("Original entry", restored.Name);
        Assert.Equal("Original summary", restored.Summary);
        Assert.Equal("Original details", restored.Details);
        Assert.Equal(EntryStatus.Draft, restored.Status);
        EntryRevision restoreRevision = await context.EntryRevisions.OrderBy(revision => revision.Id).LastAsync();
        Assert.Equal("owner", restoreRevision.AuthorId);
        Assert.Equal($"Restored revision {originalRevisionId}", restoreRevision.ChangeNote);
        Assert.Equal(world.Id, restoreRevision.WorldId);
        Assert.False(restoreRevision.IsBaseline);
    }

    [Fact]
    public async Task Edit_RejectsAStaleFormAndDoesNotRecordAnOverwrittenRevision()
    {
        await using ApplicationDbContext setup = factory.CreateContext();
        World world = TestData.AddUserWithWorld(setup, "owner");
        ICurrentUserService user = TestData.CurrentUser("owner");
        EntryService setupService = new(setup, user, new WorldAccessService(setup, user));
        int entryId = await setupService.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id, EntryTypeId = world.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Original entry", Summary = "Original summary"
        });
        EntryFormViewModel firstEdit = (await setupService.GetForEditAsync(entryId))!;
        EntryFormViewModel staleEdit = (await setupService.GetForEditAsync(entryId))!;

        firstEdit.Name = "First writer";
        Assert.True(await setupService.EditAsync(entryId, firstEdit));
        staleEdit.Name = "Stale writer";

        await Assert.ThrowsAsync<EntryConcurrencyException>(() => setupService.EditAsync(entryId, staleEdit));
        setup.ChangeTracker.Clear();
        Assert.Equal("First writer", (await setup.Entries.SingleAsync()).Name);
        Assert.Equal(2, await setup.EntryRevisions.CountAsync());
    }

    [Fact]
    public async Task ConcurrentEntityUpdates_UseTheRowVersionAsADatabaseConcurrencyToken()
    {
        await using ApplicationDbContext setup = factory.CreateContext();
        World world = TestData.AddUserWithWorld(setup, "owner");
        Entry entry = TestData.AddEntry(setup, world.Id, "owner", "Original entry");
        int entryId = entry.Id;
        await using ApplicationDbContext firstContext = factory.CreateContext();
        await using ApplicationDbContext secondContext = factory.CreateContext();
        Entry firstWriter = await firstContext.Entries.SingleAsync(candidate => candidate.Id == entryId);
        Entry secondWriter = await secondContext.Entries.SingleAsync(candidate => candidate.Id == entryId);

        secondWriter.Name = "Second writer";
        await secondContext.SaveChangesAsync();
        firstWriter.Name = "First writer";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => firstContext.SaveChangesAsync());
        setup.ChangeTracker.Clear();
        Assert.Equal("Second writer", (await setup.Entries.SingleAsync(candidate => candidate.Id == entryId)).Name);
    }

    [Fact]
    public async Task History_DeniesAccessWhenAuthorCannotAccessARecordedWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, "owner");
        TestData.AddUser(context, "author");
        World source = TestData.AddWorld(context, "owner", "Source world");
        World destination = TestData.AddWorld(context, "owner", "Destination world");
        TestData.AddMember(context, source.Id, "author", WorldRole.Author);
        TestData.AddMember(context, destination.Id, "author", WorldRole.Author);
        ICurrentUserService author = TestData.CurrentUser("author");
        EntryService service = new(context, author, new WorldAccessService(context, author));
        EntryFormViewModel form = new()
        {
            WorldId = source.Id, EntryTypeId = source.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Original entry", Summary = "Original summary"
        };
        int entryId = await service.CreateAsync(form);
        form.RowVersion = (await service.GetForEditAsync(entryId))!.RowVersion;
        form.WorldId = destination.Id;
        form.EntryTypeId = destination.EntryTypes.Single(type => type.Name == "Faction").Id;
        Assert.True(await service.EditAsync(entryId, form));
        context.WorldMembers.Remove(await context.WorldMembers.SingleAsync(member =>
            member.WorldId == source.Id && member.UserId == "author"));
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetRevisionHistoryAsync(entryId));
        await Assert.ThrowsAsync<NotFoundException>(() => service.CompareRevisionAsync(entryId, 1));
        await Assert.ThrowsAsync<NotFoundException>(() => service.RestoreRevisionAsync(entryId, 1));
    }

    [Fact]
    public async Task CreateAndEdit_RejectOverlongChangeNotesWithoutSaving()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        ICurrentUserService user = TestData.CurrentUser("owner");
        EntryService service = new(context, user, new WorldAccessService(context, user));
        EntryFormViewModel form = new()
        {
            WorldId = world.Id, EntryTypeId = world.EntryTypes.Single(type => type.Name == "Faction").Id,
            Name = "Original entry", Summary = "Original summary"
        };
        int entryId = await service.CreateAsync(form);
        form.Name = "Changed entry";
        form.ChangeNote = new string('x', EntityValidation.EntryRevision.ChangeNoteMaxLength + 1);
        form.RowVersion = (await service.GetForEditAsync(entryId))!.RowVersion;
        await Assert.ThrowsAsync<InvalidEntryEditException>(() => service.EditAsync(entryId, form));
        await Assert.ThrowsAsync<InvalidEntryEditException>(() => service.CreateAsync(form));
        context.ChangeTracker.Clear();
        Assert.Equal("Original entry", (await context.Entries.SingleAsync()).Name);
        Assert.Single(await context.EntryRevisions.ToListAsync());
    }
}
