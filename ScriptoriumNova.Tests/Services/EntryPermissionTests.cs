using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Notes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryPermissionTests : IDisposable
{
    private const string UserId = "permission-user";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static EntryService CreateService(ApplicationDbContext context, ICurrentUserService user) =>
        new(context, user, new WorldAccessService(context, user));

    private static Note NewNote(Entry entry, string authorId) => new()
    {
        EntryId = entry.Id,
        AuthorId = authorId,
        Title = "A note",
        Text = "Some note text."
    };

    private static void AssertPermissions(EntryListItemViewModel entry, bool canWrite)
    {
        Assert.Equal(canWrite, entry.CanEdit);
        Assert.Equal(canWrite, entry.CanDelete);
    }

    [Theory]
    [InlineData(WorldRole.Reader, false, false)]
    [InlineData(WorldRole.Reader, true, false)]
    [InlineData(WorldRole.Author, false, true)]
    [InlineData(WorldRole.Owner, false, true)]
    public async Task ReadModels_UseWorldRoleRatherThanAuthorshipOrGlobalRole(
        WorldRole role, bool isAdministrator, bool canWrite)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, UserId);
        TestData.AddMember(context, world.Id, UserId, role);
        Entry ownEntry = TestData.AddEntry(context, world.Id, UserId, "Own entry");
        Entry otherEntry = TestData.AddEntry(context, world.Id, "owner", "Other entry");
        context.Notes.AddRange(NewNote(ownEntry, UserId), NewNote(ownEntry, "owner"));
        await context.SaveChangesAsync();
        ICurrentUserService user = TestData.CurrentUser(UserId, isAdministrator);
        EntryService entries = CreateService(context, user);

        var paged = await entries.GetPagedAsync(new EntryQuery());
        var recent = (await entries.GetRecentAsync(6)).ToList();
        var type = await new EntryTypeService(context, user).GetDetailsAsync(ownEntry.EntryTypeId);
        var preview = await new WorldService(context, user, new WorldAccessService(context, user)).GetDetailsAsync(world.Id);

        Assert.Equal(2, paged.Items.Count);
        Assert.Equal(2, recent.Count);
        Assert.Equal(2, type!.Entries.Count());
        Assert.Equal(2, preview.Entries.Count());
        Assert.All(paged.Items.Concat(recent).Concat(type.Entries).Concat(preview.Entries),
            entry => AssertPermissions(entry, canWrite));

        foreach (int id in new[] { ownEntry.Id, otherEntry.Id })
        {
            EntryDetailsViewModel? details = await entries.GetDetailsAsync(id);
            Assert.NotNull(details);
            Assert.Equal(canWrite, details.CanEdit);
            Assert.Equal(canWrite, details.CanDelete);
            Assert.Equal(canWrite, details.CanAddNote);
            Assert.All(details.Notes, note => Assert.Equal(canWrite, note.CanDelete));
        }
        Assert.Equal(2, (await entries.GetDetailsAsync(ownEntry.Id))!.Notes.Count());
    }

    [Fact]
    public async Task CardCollections_KeepPermissionsScopedToEachWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World owned = TestData.AddUserWithWorld(context, UserId, "Owned");
        World writable = TestData.AddUserWithWorld(context, "author-world-owner", "Writable");
        World readOnly = TestData.AddUserWithWorld(context, "reader-world-owner", "Read only");
        World hidden = TestData.AddUserWithWorld(context, "hidden-owner", "Hidden");
        TestData.AddMember(context, writable.Id, UserId, WorldRole.Author);
        TestData.AddMember(context, readOnly.Id, UserId, WorldRole.Reader);
        TestData.AddEntry(context, owned.Id, UserId, "Owned entry");
        TestData.AddEntry(context, writable.Id, "author-world-owner", "Writable entry");
        TestData.AddEntry(context, readOnly.Id, UserId, "Read-only entry");
        TestData.AddEntry(context, hidden.Id, "hidden-owner", "Hidden entry");
        ICurrentUserService user = TestData.CurrentUser(UserId);
        EntryService service = CreateService(context, user);
        var paged = await service.GetPagedAsync(new EntryQuery());
        var recent = (await service.GetRecentAsync(6)).ToList();
        var type = await new EntryTypeService(context, user).GetDetailsAsync(1);

        Assert.Equal(3, paged.TotalCount);
        Assert.Equal(3, recent.Count);
        Assert.Equal(3, type!.Entries.Count());
        Assert.All(paged.Items.Concat(recent).Concat(type.Entries), entry =>
        {
            Assert.NotEqual(hidden.Id, entry.WorldId);
            AssertPermissions(entry, entry.WorldId != readOnly.Id);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonMember_CannotReadEntriesEvenAsAdministrator(bool isAdministrator)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, UserId);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        ICurrentUserService user = TestData.CurrentUser(UserId, isAdministrator);
        EntryService service = CreateService(context, user);

        Assert.Empty((await service.GetPagedAsync(new EntryQuery())).Items);
        Assert.Empty(await service.GetRecentAsync(6));
        Assert.Null(await service.GetDetailsAsync(entry.Id));
        Assert.Empty((await new EntryTypeService(context, user).GetDetailsAsync(entry.EntryTypeId))!.Entries);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            new WorldService(context, user, new WorldAccessService(context, user)).GetDetailsAsync(world.Id));
    }

    [Fact]
    public async Task Details_RefreshPermissionsAfterRoleChange_AndKeepNoteLimitSeparate()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, UserId);
        TestData.AddMember(context, world.Id, UserId, WorldRole.Author);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        for (int i = 0; i < EntityValidation.Note.MaxNotesPerEntry; i++)
        {
            context.Notes.Add(NewNote(entry, "owner"));
        }
        await context.SaveChangesAsync();
        EntryService service = CreateService(context, TestData.CurrentUser(UserId));

        EntryDetailsViewModel? before = await service.GetDetailsAsync(entry.Id);
        Assert.NotNull(before);
        Assert.True(before.CanAddNote);
        Assert.Equal(EntityValidation.Note.MaxNotesPerEntry, before.Notes.Count());

        WorldMember membership = context.WorldMembers.Single(m => m.WorldId == world.Id && m.UserId == UserId);
        membership.Role = WorldRole.Reader;
        await context.SaveChangesAsync();

        EntryDetailsViewModel? after = await service.GetDetailsAsync(entry.Id);
        Assert.NotNull(after);
        Assert.False(after.CanEdit);
        Assert.False(after.CanDelete);
        Assert.False(after.CanAddNote);
        Assert.All(after.Notes, note => Assert.False(note.CanDelete));
    }

    [Fact]
    public void NewReadModels_DenyActionsByDefault()
    {
        AssertPermissions(new EntryListItemViewModel(), false);
        EntryDetailsViewModel details = new();
        Assert.False(details.CanEdit);
        Assert.False(details.CanDelete);
        Assert.False(details.CanAddNote);
        Assert.False(new NoteViewModel().CanDelete);
    }
}
