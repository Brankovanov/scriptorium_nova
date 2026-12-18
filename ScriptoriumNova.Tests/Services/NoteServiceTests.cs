using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Notes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class NoteServiceTests : IDisposable
{
    private const string UserId = "note-service-user";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static NoteService CreateService(ApplicationDbContext context) =>
        new(context, TestData.CurrentUser(UserId));

    private async Task<Entry> AddEntryAsync(ApplicationDbContext context)
    {
        World world = TestData.AddUserWithWorld(context, UserId);
        EntryType type = await context.EntryTypes.FirstAsync();
        return TestData.AddEntry(context, world.Id, UserId, "Test Entry", type.Id, "Summary");
    }

    [Fact]
    public async Task EntryExistsAsync_ReturnsTrueAndFalse()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);
        NoteService service = CreateService(context);

        Assert.True(await service.EntryExistsAsync(entry.Id));
        Assert.False(await service.EntryExistsAsync(999));
    }

    [Fact]
    public async Task CountByEntryAsync_CountsOnlyNotesForRequestedEntry()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry first = await AddEntryAsync(context);
        Entry second = TestData.AddEntry(
            context, first.WorldId, UserId, "Second Entry", first.EntryTypeId, "Summary");
        context.Notes.AddRange(
            new Note { Title = "One", Text = "Text", EntryId = first.Id, AuthorId = UserId },
            new Note { Title = "Two", Text = "Text", EntryId = first.Id, AuthorId = UserId },
            new Note { Title = "Three", Text = "Text", EntryId = second.Id, AuthorId = UserId });
        await context.SaveChangesAsync();

        NoteService service = CreateService(context);

        Assert.Equal(2, await service.CountByEntryAsync(first.Id));
        Assert.Equal(1, await service.CountByEntryAsync(second.Id));
        Assert.Equal(0, await service.CountByEntryAsync(999));
    }

    [Fact]
    public async Task AddAsync_TrimsAndCreatesNote()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);
        NoteService service = CreateService(context);

        await service.AddAsync(new NoteFormViewModel
        {
            EntryId = entry.Id,
            Title = "  Important  ",
            Text = "  Note text  "
        });

        Note note = Assert.Single(context.Notes);
        Assert.Equal("Important", note.Title);
        Assert.Equal("Note text", note.Text);
        Assert.Equal(entry.Id, note.EntryId);
    }

    [Fact]
    public async Task AddAsync_RejectsMoreThanMaximumNotes()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);

        context.Notes.AddRange(Enumerable.Range(1, EntityValidation.Note.MaxNotesPerEntry)
            .Select(index => new Note
            {
                Title = $"Note {index}",
                Text = "Text",
                EntryId = entry.Id,
                AuthorId = UserId
            }));
        await context.SaveChangesAsync();

        NoteService service = CreateService(context);

        NoteLimitExceededException exception = await Assert.ThrowsAsync<NoteLimitExceededException>(() =>
            service.AddAsync(new NoteFormViewModel
            {
                EntryId = entry.Id,
                Title = "Extra",
                Text = "This note exceeds the limit"
            }));

        Assert.Contains(EntityValidation.Note.MaxNotesPerEntry.ToString(), exception.Message);
        Assert.Equal(EntityValidation.Note.MaxNotesPerEntry, await context.Notes.CountAsync(n => n.EntryId == entry.Id));
    }

    [Fact]
    public async Task DeleteAsync_RemovesNoteAndReturnsEntryId()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);
        Note note = new() { Title = "Delete", Text = "Text", EntryId = entry.Id, AuthorId = UserId };
        context.Notes.Add(note);
        await context.SaveChangesAsync();

        NoteService service = CreateService(context);
        int? entryId = await service.DeleteAsync(note.Id);

        Assert.Equal(entry.Id, entryId);
        Assert.False(await context.Notes.AnyAsync(n => n.Id == note.Id));
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal(("note.deleted", entry.WorldId, UserId, UserId), (log.Action, log.WorldId, log.ActorId, log.SubjectUserId));
    }

    [Fact]
    public async Task DeleteAsync_MissingNoteReturnsNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        NoteService service = CreateService(context);

        Assert.Null(await service.DeleteAsync(999));
    }

    [Fact]
    public async Task NotesCannotBeAddedToOrDeletedFromAnotherWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry ownEntry = await AddEntryAsync(context);
        World otherWorld = TestData.AddUserWithWorld(context, "other-note-user");
        Entry otherEntry = TestData.AddEntry(
            context, otherWorld.Id, "other-note-user", "Other Entry");
        Note otherNote = new()
        {
            Title = "Other note",
            Text = "Private note text",
            EntryId = otherEntry.Id,
            AuthorId = "other-note-user"
        };
        context.Notes.Add(otherNote);
        await context.SaveChangesAsync();

        NoteService service = CreateService(context);

        Assert.False(await service.EntryExistsAsync(otherEntry.Id));
        Assert.Equal(0, await service.CountByEntryAsync(otherEntry.Id));
        Assert.Null(await service.DeleteAsync(otherNote.Id));
        await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.NotFoundException>(() =>
            service.AddAsync(new NoteFormViewModel
            {
                EntryId = otherEntry.Id,
                Title = "New note",
                Text = "Note text is long enough"
            }));
    }
}
