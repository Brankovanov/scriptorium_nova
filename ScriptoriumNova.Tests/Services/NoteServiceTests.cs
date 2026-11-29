using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Notes;

namespace ScriptoriumNova.Tests.Services;

public sealed class NoteServiceTests : IDisposable
{
    private readonly Infrastructure.TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private async Task<Entry> AddEntryAsync(ApplicationDbContext context)
    {
        EntryType type = new() { Name = "Faction" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();
        Entry entry = new() { Name = "Test Entry", Summary = "Summary", EntryTypeId = type.Id };
        context.Entries.Add(entry);
        await context.SaveChangesAsync();
        return entry;
    }

    [Fact]
    public async Task EntryExistsAsync_ReturnsTrueAndFalse()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);
        NoteService service = new(context);

        Assert.True(await service.EntryExistsAsync(entry.Id));
        Assert.False(await service.EntryExistsAsync(999));
    }

    [Fact]
    public async Task CountByEntryAsync_CountsOnlyNotesForRequestedEntry()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry first = await AddEntryAsync(context);
        Entry second = new() { Name = "Second Entry", Summary = "Summary", EntryTypeId = first.EntryTypeId };
        context.Entries.Add(second);
        await context.SaveChangesAsync();
        context.Notes.AddRange(
            new Note { Title = "One", Text = "Text", EntryId = first.Id },
            new Note { Title = "Two", Text = "Text", EntryId = first.Id },
            new Note { Title = "Three", Text = "Text", EntryId = second.Id });
        await context.SaveChangesAsync();

        NoteService service = new(context);

        Assert.Equal(2, await service.CountByEntryAsync(first.Id));
        Assert.Equal(1, await service.CountByEntryAsync(second.Id));
        Assert.Equal(0, await service.CountByEntryAsync(999));
    }

    [Fact]
    public async Task AddAsync_TrimsAndCreatesNote()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);
        NoteService service = new(context);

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
    public async Task DeleteAsync_RemovesNoteAndReturnsEntryId()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        Entry entry = await AddEntryAsync(context);
        Note note = new() { Title = "Delete", Text = "Text", EntryId = entry.Id };
        context.Notes.Add(note);
        await context.SaveChangesAsync();

        NoteService service = new(context);
        int? entryId = await service.DeleteAsync(note.Id);

        Assert.Equal(entry.Id, entryId);
        Assert.False(await context.Notes.AnyAsync(n => n.Id == note.Id));
    }

    [Fact]
    public async Task DeleteAsync_MissingNoteReturnsNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        NoteService service = new(context);

        Assert.Null(await service.DeleteAsync(999));
    }
}
