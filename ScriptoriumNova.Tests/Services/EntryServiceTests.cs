using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryServiceTests : IDisposable
{
    private readonly Infrastructure.TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private EntryType AddType(ApplicationDbContext context, string name = "Faction")
    {
        EntryType type = new() { Name = name, Description = $"{name} description" };
        context.EntryTypes.Add(type);
        context.SaveChanges();
        return type;
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAlphabeticalEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        context.Entries.AddRange(
            new Entry { Name = "Zephyr", Summary = "A summary", EntryTypeId = type.Id },
            new Entry { Name = "Alpha", Summary = "A summary", EntryTypeId = type.Id });
        await context.SaveChangesAsync();

        EntryService service = new(context);
        var result = (await service.GetAllAsync()).ToList();

        Assert.Equal(new[] { "Alpha", "Zephyr" }, result.Select(e => e.Name));
        Assert.All(result, entry => Assert.Equal(type.Name, entry.EntryTypeName));
    }

    [Fact]
    public async Task GetAllAsync_FiltersBySearchTermAndType()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType faction = AddType(context, "Faction");
        EntryType location = AddType(context, "Location");
        context.Entries.AddRange(
            new Entry { Name = "North Watch", Summary = "A summary", EntryTypeId = faction.Id },
            new Entry { Name = "North Gate", Summary = "A summary", EntryTypeId = location.Id },
            new Entry { Name = "South Watch", Summary = "A summary", EntryTypeId = faction.Id });
        await context.SaveChangesAsync();

        EntryService service = new(context);
        var result = await service.GetAllAsync(" north ", faction.Id);

        Assert.Single(result);
        Assert.Equal("North Watch", result.Single().Name);
    }

    [Fact]
    public async Task GetDetailsAsync_ReturnsEntryAndOrderedNotes()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        Entry entry = new() { Name = "The Realm", Summary = "A summary", Details = "Details", EntryTypeId = type.Id };
        context.Entries.Add(entry);
        await context.SaveChangesAsync();
        context.Notes.AddRange(
            new Note { Title = "Older", Text = "Old text", EntryId = entry.Id, CreatedOn = DateTime.UtcNow.AddDays(-1) },
            new Note { Title = "Newer", Text = "New text", EntryId = entry.Id, CreatedOn = DateTime.UtcNow });
        await context.SaveChangesAsync();

        EntryService service = new(context);
        EntryDetailsViewModel? result = await service.GetDetailsAsync(entry.Id);

        Assert.NotNull(result);
        Assert.Equal("The Realm", result.Name);
        Assert.Equal(type.Name, result.EntryTypeName);
        Assert.Equal("Newer", result.Notes.First().Title);
        Assert.Equal(entry.Id, result.NewNote.EntryId);
    }

    [Fact]
    public async Task GetDetailsAsync_MissingEntry_ReturnsNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryService service = new(context);

        Assert.Null(await service.GetDetailsAsync(999));
    }

    [Fact]
    public async Task GetForEditAndDelete_ReturnViewModelsOrNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        Entry entry = new() { Name = "Editable", Summary = "A summary", Details = "Details", EntryTypeId = type.Id };
        context.Entries.Add(entry);
        await context.SaveChangesAsync();

        EntryService service = new(context);
        EntryFormViewModel? edit = await service.GetForEditAsync(entry.Id);
        EntryDeleteViewModel? delete = await service.GetForDeleteAsync(entry.Id);

        Assert.Equal("Editable", edit!.Name);
        Assert.Equal("Editable", delete!.Name);
        Assert.Equal(0, delete.NotesCount);
        Assert.Null(await service.GetForEditAsync(999));
        Assert.Null(await service.GetForDeleteAsync(999));
    }

    [Fact]
    public async Task CreateAsync_TrimsFieldsAndCreatesEntry()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        EntryService service = new(context);

        int id = await service.CreateAsync(new EntryFormViewModel
        {
            Name = "  New Entry  ",
            Summary = "  A summary  ",
            Details = "  Details  ",
            EntryTypeId = type.Id
        });

        Entry? created = await context.Entries.FindAsync(id);
        Assert.NotNull(created);
        Assert.Equal("New Entry", created.Name);
        Assert.Equal("A summary", created.Summary);
        Assert.Equal("Details", created.Details);
    }

    [Fact]
    public async Task CreateAsync_BlankDetailsStoresNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        EntryService service = new(context);

        int id = await service.CreateAsync(new EntryFormViewModel
        {
            Name = "No Details",
            Summary = "A summary",
            Details = "   ",
            EntryTypeId = type.Id
        });

        Assert.Null((await context.Entries.FindAsync(id))!.Details);
    }

    [Fact]
    public async Task EditAsync_UpdatesAndTrimsFields()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType faction = AddType(context, "Faction");
        EntryType location = AddType(context, "Location");
        Entry entry = new() { Name = "Old", Summary = "Old summary", EntryTypeId = faction.Id };
        context.Entries.Add(entry);
        await context.SaveChangesAsync();

        EntryService service = new(context);
        bool edited = await service.EditAsync(entry.Id, new EntryFormViewModel
        {
            Name = "  New  ",
            Summary = "  New summary  ",
            Details = "   ",
            EntryTypeId = location.Id
        });

        await context.Entry(entry).ReloadAsync();
        Assert.True(edited);
        Assert.Equal("New", entry.Name);
        Assert.Equal("New summary", entry.Summary);
        Assert.Null(entry.Details);
        Assert.Equal(location.Id, entry.EntryTypeId);
    }

    [Fact]
    public async Task EditAsync_MissingEntry_ReturnsFalse()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryService service = new(context);

        Assert.False(await service.EditAsync(999, new EntryFormViewModel
        {
            Name = "Name",
            Summary = "Summary",
            EntryTypeId = 1
        }));
    }

    [Fact]
    public async Task DeleteAsync_RemovesEntryAndNotes()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        Entry entry = new() { Name = "Delete Me", Summary = "A summary", EntryTypeId = type.Id };
        context.Entries.Add(entry);
        await context.SaveChangesAsync();
        context.Notes.Add(new Note { Title = "A note", Text = "Note text", EntryId = entry.Id });
        await context.SaveChangesAsync();

        EntryService service = new(context);
        bool deleted = await service.DeleteAsync(entry.Id);

        Assert.True(deleted);
        Assert.False(await context.Entries.AnyAsync(e => e.Id == entry.Id));
        Assert.False(await context.Notes.AnyAsync(n => n.EntryId == entry.Id));
    }

    [Fact]
    public async Task DeleteAsync_MissingEntry_ReturnsFalse()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryService service = new(context);

        Assert.False(await service.DeleteAsync(999));
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsNewestLimitedEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        context.Entries.AddRange(
            new Entry { Name = "Old", Summary = "Summary", EntryTypeId = type.Id, CreatedOn = DateTime.UtcNow.AddDays(-2) },
            new Entry { Name = "Middle", Summary = "Summary", EntryTypeId = type.Id, CreatedOn = DateTime.UtcNow.AddDays(-1) },
            new Entry { Name = "New", Summary = "Summary", EntryTypeId = type.Id, CreatedOn = DateTime.UtcNow });
        await context.SaveChangesAsync();

        EntryService service = new(context);
        var result = (await service.GetRecentAsync(2)).ToList();

        Assert.Equal(new[] { "New", "Middle" }, result.Select(e => e.Name));
    }

    [Fact]
    public async Task NameExistsInTypeAsync_ChecksTypeAndOptionalExclusion()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType faction = AddType(context, "Faction");
        EntryType location = AddType(context, "Location");
        Entry entry = new() { Name = "Unique Name", Summary = "Summary", EntryTypeId = faction.Id };
        context.Entries.Add(entry);
        context.Entries.Add(new Entry { Name = "Unique Name", Summary = "Summary", EntryTypeId = location.Id });
        await context.SaveChangesAsync();

        EntryService service = new(context);

        Assert.True(await service.NameExistsInTypeAsync("  Unique Name  ", faction.Id));
        Assert.False(await service.NameExistsInTypeAsync("Unique Name", faction.Id, entry.Id));
        Assert.False(await service.NameExistsInTypeAsync("Missing", faction.Id));
    }
}
