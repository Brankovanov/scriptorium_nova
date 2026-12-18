using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryServiceTests : IDisposable
{
    private const string UserId = "entry-service-user";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static World AddWorkspace(ApplicationDbContext context) =>
        context.Worlds.SingleOrDefault(world => world.OwnerId == UserId)
        ?? TestData.AddUserWithWorld(context, UserId);

    private static Entry NewEntry(
        World world,
        int entryTypeId,
        string name,
        string summary,
        string? details = null,
        DateTime? createdOn = null) => new()
    {
        Name = name,
        Summary = summary,
        Details = details,
        EntryTypeId = entryTypeId,
        WorldId = world.Id,
        CreatedById = UserId,
        CreatedOn = createdOn ?? DateTime.UtcNow
    };

    private static Note NewNote(Entry entry, string title, string text, DateTime? createdOn = null) => new()
    {
        EntryId = entry.Id,
        AuthorId = UserId,
        Title = title,
        Text = text,
        CreatedOn = createdOn ?? DateTime.UtcNow
    };

    private static EntryService CreateService(ApplicationDbContext context) =>
        new(context, TestData.CurrentUser(UserId), new WorldAccessService(context, TestData.CurrentUser(UserId)));

    private EntryType AddType(ApplicationDbContext context, string name = "Faction")
    {
        World world = AddWorkspace(context);
        EntryType? existingType = context.EntryTypes.SingleOrDefault(type => type.WorldId == world.Id && type.Name == name);
        if (existingType is not null)
        {
            return existingType;
        }

        EntryType type = new() { WorldId = world.Id, Name = name, Description = $"{name} description" };
        context.EntryTypes.Add(type);
        context.SaveChanges();
        return type;
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsAlphabeticalEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        context.Entries.AddRange(
            NewEntry(world, type.Id, "Zephyr", "A summary"),
            NewEntry(world, type.Id, "Alpha", "A summary"));
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        var result = (await service.GetPagedAsync(new EntryQuery())).Items.ToList();

        Assert.Equal(new[] { "Alpha", "Zephyr" }, result.Select(e => e.Name));
        Assert.All(result, entry => Assert.Equal(type.Name, entry.EntryTypeName));
        Assert.All(result, entry => Assert.Equal(EntryStatus.Draft, entry.Status));
    }

    [Fact]
    public async Task GetPagedAsync_FiltersBySearchTermAndType()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType faction = AddType(context, "Faction");
        EntryType location = AddType(context, "Location");
        World world = AddWorkspace(context);
        context.Entries.AddRange(
            NewEntry(world, faction.Id, "North Watch", "A summary"),
            NewEntry(world, location.Id, "North Gate", "A summary"),
            NewEntry(world, faction.Id, "South Watch", "A summary"));
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        var result = (await service.GetPagedAsync(new EntryQuery { SearchTerm = " north ", EntryTypeId = faction.Id })).Items;

        Assert.Single(result);
        Assert.Equal("North Watch", result.Single().Name);
    }

    [Fact]
    public async Task GetDetailsAsync_ReturnsEntryAndOrderedNotes()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, type.Id, "The Realm", "A summary", "Details");
        entry.Status = EntryStatus.Retconned;
        context.Entries.Add(entry);
        await context.SaveChangesAsync();
        context.Notes.AddRange(
            NewNote(entry, "Older", "Old text", DateTime.UtcNow.AddDays(-1)),
            NewNote(entry, "Newer", "New text", DateTime.UtcNow));
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        EntryDetailsViewModel? result = await service.GetDetailsAsync(entry.Id);

        Assert.NotNull(result);
        Assert.Equal("The Realm", result.Name);
        Assert.Equal(type.Name, result.EntryTypeName);
        Assert.Equal(EntryStatus.Retconned, result.Status);
        Assert.Equal("Newer", result.Notes.First().Title);
        Assert.Equal(entry.Id, result.NewNote.EntryId);
    }

    [Fact]
    public async Task GetDetailsAsync_MissingEntry_ReturnsNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryService service = CreateService(context);

        Assert.Null(await service.GetDetailsAsync(999));
    }

    [Fact]
    public async Task GetForEditAndDelete_ReturnViewModelsOrNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, type.Id, "Editable", "A summary", "Details");
        context.Entries.Add(entry);
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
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
        World world = AddWorkspace(context);
        EntryService service = CreateService(context);

        int id = await service.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id,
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
        Assert.Equal(EntryStatus.Draft, created.Status);
    }

    [Fact]
    public async Task CreateAndEditAsync_NormalizesDeduplicatesAndReusesWorldTags()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        World otherWorld = TestData.AddWorld(context, UserId, "Other world");
        EntryService service = CreateService(context);

        int firstId = await service.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id,
            Name = "First tagged entry",
            Summary = "A valid summary.",
            EntryTypeId = type.Id,
            TagInput = " Ancient, MAGIC, ancient, "
        });
        int secondId = await service.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id,
            Name = "Second tagged entry",
            Summary = "Another valid summary.",
            EntryTypeId = type.Id,
            TagInput = "magic, Future"
        });
        EntryType otherType = otherWorld.EntryTypes.Single(entryType => entryType.Name == "Faction");
        await service.CreateAsync(new EntryFormViewModel
        {
            WorldId = otherWorld.Id,
            Name = "Other world's entry",
            Summary = "Another valid summary.",
            EntryTypeId = otherType.Id,
            TagInput = "MAGIC"
        });

        Assert.Equal(new[] { "ancient", "future", "magic" }, await context.Tags
            .Where(tag => tag.WorldId == world.Id)
            .OrderBy(tag => tag.Name)
            .Select(tag => tag.Name)
            .ToArrayAsync());
        int magicTagId = await context.Tags.Where(tag => tag.WorldId == world.Id && tag.Name == "magic")
            .Select(tag => tag.Id).SingleAsync();
        Assert.Equal(2, await context.EntryTags.CountAsync(link => link.TagId == magicTagId));
        Assert.Equal(2, await context.Tags.CountAsync(tag => tag.NameNormalized == "MAGIC"));
        Assert.Equal("future, magic", (await service.GetForEditAsync(secondId))!.TagInput);
        Assert.Equal(new[] { "ancient", "magic" }, (await service.GetDetailsAsync(firstId))!.Tags);
        Assert.Equal(new[] { "ancient", "magic" }, (await service.GetPagedAsync(new EntryQuery())).Items
            .Single(item => item.Id == firstId).Tags);

        Assert.True(await service.EditAsync(secondId, new EntryFormViewModel
        {
            WorldId = world.Id,
            Name = "Second tagged entry",
            Summary = "Another valid summary.",
            EntryTypeId = type.Id,
            TagInput = "Future, time",
            RowVersion = (await service.GetForEditAsync(secondId))!.RowVersion
        }));

        Assert.Equal(new[] { "ancient", "future", "magic", "time" }, await context.Tags
            .Where(tag => tag.WorldId == world.Id)
            .OrderBy(tag => tag.Name)
            .Select(tag => tag.Name)
            .ToArrayAsync());
        Assert.Equal(new[] { "ancient", "magic" }, await context.EntryTags
            .Where(link => link.EntryId == firstId)
            .Select(link => link.Tag.Name)
            .OrderBy(name => name)
            .ToArrayAsync());
        Assert.Equal(new[] { "future", "time" }, await context.EntryTags
            .Where(link => link.EntryId == secondId)
            .Select(link => link.Tag.Name)
            .OrderBy(name => name)
            .ToArrayAsync());
    }

    [Fact]
    public async Task CreateAsync_RejectsTooManyOrOverlongTags()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        EntryService service = CreateService(context);
        EntryFormViewModel form = new()
        {
            WorldId = world.Id,
            Name = "Too many tags",
            Summary = "A valid summary.",
            EntryTypeId = type.Id,
            TagInput = string.Join(", ", Enumerable.Range(1, EntityValidation.Tag.MaxTagsPerEntry + 1)
                .Select(index => $"tag{index}"))
        };

        await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.InvalidEntryTagsException>(
            () => service.CreateAsync(form));
        form.TagInput = new string('x', EntityValidation.Tag.NameMaxLength + 1);
        await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.InvalidEntryTagsException>(
            () => service.CreateAsync(form));
        Assert.Empty(await context.Entries.ToListAsync());
    }

    [Fact]
    public async Task CreateAsync_BlankDetailsStoresNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        EntryService service = CreateService(context);

        int id = await service.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id,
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
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, faction.Id, "Old", "Old summary");
        context.Entries.Add(entry);
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        bool edited = await service.EditAsync(entry.Id, new EntryFormViewModel
        {
            WorldId = world.Id,
            Name = "  New  ",
            Summary = "  New summary  ",
            Details = "   ",
            Status = EntryStatus.Canon,
            EntryTypeId = location.Id,
            RowVersion = entry.RowVersion
        });

        await context.Entry(entry).ReloadAsync();
        Assert.True(edited);
        Assert.Equal("New", entry.Name);
        Assert.Equal("New summary", entry.Summary);
        Assert.Null(entry.Details);
        Assert.Equal(EntryStatus.Canon, entry.Status);
        Assert.Equal(location.Id, entry.EntryTypeId);
    }

    [Fact]
    public async Task EditAsync_RejectsTypeChangeWhenEntryHasRelationships()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType faction = AddType(context, "Faction");
        EntryType location = AddType(context, "Location");
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, faction.Id, "Linked", "Original summary");
        Entry target = NewEntry(world, location.Id, "Target", "Target summary");
        context.Entries.AddRange(entry, target);
        RelationshipType relationshipType = new() { WorldId = world.Id, Name = "based in" };
        context.RelationshipTypes.Add(relationshipType);
        await context.SaveChangesAsync();
        context.Relationships.Add(new Relationship
        {
            WorldId = world.Id,
            RelationshipTypeId = relationshipType.Id,
            SourceEntryId = entry.Id,
            TargetEntryId = target.Id
        });
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.InvalidEntryEditException>(() =>
            service.EditAsync(entry.Id, new EntryFormViewModel
            {
                WorldId = world.Id,
                Name = "Changed",
                Summary = "Changed summary",
                EntryTypeId = location.Id
            }));

        await context.Entry(entry).ReloadAsync();
        Assert.Equal(faction.Id, entry.EntryTypeId);
        Assert.Equal("Linked", entry.Name);
    }

    [Fact]
    public async Task EditAsync_InvalidStatusRejectsTheUpdate()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, type.Id, "Unchanged", "Original summary");
        context.Entries.Add(entry);
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.InvalidEntryStatusException>(() =>
            service.EditAsync(entry.Id, new EntryFormViewModel
            {
                WorldId = world.Id,
                Name = "Changed",
                Summary = "Changed summary",
                Status = (EntryStatus)99,
                EntryTypeId = type.Id
            }));

        await context.Entry(entry).ReloadAsync();
        Assert.Equal("Unchanged", entry.Name);
        Assert.Equal(EntryStatus.Draft, entry.Status);
    }

    [Fact]
    public async Task EditAsync_MissingEntry_ReturnsFalse()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryService service = CreateService(context);

        Assert.False(await service.EditAsync(999, new EntryFormViewModel
        {
            Name = "Name",
            Summary = "Summary",
            EntryTypeId = 1
        }));
    }

    [Fact]
    public async Task DeleteAsync_HidesEntryAndNotes()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, type.Id, "Delete Me", "A summary");
        context.Entries.Add(entry);
        await context.SaveChangesAsync();
        context.Notes.Add(NewNote(entry, "A note", "Note text"));
        Tag tag = new() { WorldId = world.Id, Name = "delete-tag" };
        context.Tags.Add(tag);
        await context.SaveChangesAsync();
        context.EntryTags.Add(new EntryTag { EntryId = entry.Id, TagId = tag.Id, WorldId = world.Id });
        RelationshipType relationshipType = new() { WorldId = world.Id, Name = "based in" };
        context.RelationshipTypes.Add(relationshipType);
        await context.SaveChangesAsync();
        Entry target = NewEntry(world, type.Id, "Target", "A summary");
        context.Entries.Add(target);
        await context.SaveChangesAsync();
        context.Relationships.Add(new Relationship
        {
            SourceEntryId = entry.Id,
            TargetEntryId = target.Id,
            RelationshipTypeId = relationshipType.Id,
            WorldId = world.Id
        });
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        bool deleted = await service.DeleteAsync(entry.Id);

        Assert.True(deleted);
        Assert.False(await context.Entries.AnyAsync(e => e.Id == entry.Id));
        Assert.False(await context.Notes.AnyAsync(n => n.EntryId == entry.Id));
        Assert.False(await context.Relationships.AnyAsync(relationship =>
            relationship.SourceEntryId == entry.Id || relationship.TargetEntryId == entry.Id));
        Assert.False(await context.EntryTags.AnyAsync(link => link.EntryId == entry.Id));
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal(("entry.deleted", world.Id, UserId, $"Entry ID: {entry.Id}"), (log.Action, log.WorldId, log.ActorId, log.Detail));
    }

    [Fact]
    public async Task DeleteAsync_MissingEntry_ReturnsFalse()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryService service = CreateService(context);

        Assert.False(await service.DeleteAsync(999));
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsNewestLimitedEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        context.Entries.AddRange(
            NewEntry(world, type.Id, "Old", "Summary", createdOn: DateTime.UtcNow.AddDays(-2)),
            NewEntry(world, type.Id, "Middle", "Summary", createdOn: DateTime.UtcNow.AddDays(-1)),
            NewEntry(world, type.Id, "New", "Summary", createdOn: DateTime.UtcNow));
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);
        var result = (await service.GetRecentAsync(2)).ToList();

        Assert.Equal(new[] { "New", "Middle" }, result.Select(e => e.Name));
    }

    [Fact]
    public async Task NameExistsInTypeAsync_ChecksTypeAndOptionalExclusion()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType faction = AddType(context, "Faction");
        EntryType location = AddType(context, "Location");
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, faction.Id, "Unique Name", "Summary");
        context.Entries.Add(entry);
        context.Entries.Add(NewEntry(world, location.Id, "Unique Name", "Summary"));
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);

        Assert.True(await service.NameExistsInTypeAsync("  UNIQUE NAME  ", faction.Id, world.Id));
        Assert.False(await service.NameExistsInTypeAsync("unique name", faction.Id, world.Id, entry.Id));
        Assert.False(await service.NameExistsInTypeAsync("Missing", faction.Id, world.Id));
    }

    [Fact]
    public async Task ServiceMethods_DoNotExposeOrMutateEntriesFromOtherWorlds()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World ownWorld = AddWorkspace(context);
        Entry ownEntry = NewEntry(ownWorld, type.Id, "My Entry", "A summary");
        context.Entries.Add(ownEntry);
        World otherWorld = TestData.AddUserWithWorld(context, "other-entry-user");
        Entry otherEntry = TestData.AddEntry(context, otherWorld.Id, "other-entry-user", "Other Entry");
        await context.SaveChangesAsync();

        EntryService service = CreateService(context);

        Assert.Equal(new[] { "My Entry" }, (await service.GetPagedAsync(new EntryQuery())).Items.Select(entry => entry.Name));
        Assert.Null(await service.GetDetailsAsync(otherEntry.Id));
        Assert.False(await service.EditAsync(otherEntry.Id, new EntryFormViewModel
        {
            Name = "Changed",
            Summary = "A changed summary",
            EntryTypeId = type.Id
        }));
        Assert.False(await service.DeleteAsync(otherEntry.Id));
    }

    [Fact]
    public async Task ReaderCanViewButCannotEditOrCreateEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryType type = AddType(context);
        World world = AddWorkspace(context);
        Entry entry = NewEntry(world, type.Id, "Read Only", "A summary");
        context.Entries.Add(entry);
        await context.SaveChangesAsync();
        const string readerId = "reader-user";
        TestData.AddUser(context, readerId);
        TestData.AddMember(context, world.Id, readerId, WorldRole.Reader);
        EntryService service = new(context, TestData.CurrentUser(readerId), new WorldAccessService(context, TestData.CurrentUser(readerId)));

        Assert.NotNull(await service.GetDetailsAsync(entry.Id));
        Assert.Null(await service.GetForEditAsync(entry.Id));
        Assert.False(await service.EditAsync(entry.Id, new EntryFormViewModel
        {
            Name = "Changed",
            Summary = "A changed summary",
            Status = EntryStatus.Canon,
            EntryTypeId = type.Id
        }));
        Assert.Equal(EntryStatus.Draft, entry.Status);
        await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.ForbiddenException>(() =>
            service.CreateAsync(new EntryFormViewModel
            {
                WorldId = world.Id,
                Name = "Another Entry",
                Summary = "A valid summary",
                EntryTypeId = type.Id
            }));
    }
}
