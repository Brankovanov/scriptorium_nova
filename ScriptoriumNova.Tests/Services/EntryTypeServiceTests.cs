using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryTypeServiceTests : IDisposable
{
    private const string UserId = "entry-type-service-user";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static EntryTypeService CreateService(ApplicationDbContext context) =>
        new(context, TestData.CurrentUser(UserId));

    private static World AddWorkspace(ApplicationDbContext context) =>
        context.Worlds.SingleOrDefault(world => world.OwnerId == UserId)
        ?? TestData.AddUserWithWorld(context, UserId);

    private static Entry NewEntry(World world, EntryType type, string name, string summary) => new()
    {
        Name = name,
        Summary = summary,
        EntryTypeId = type.Id,
        WorldId = world.Id,
        CreatedById = UserId
    };

    private async Task ClearEntryTypesAsync(ApplicationDbContext context)
    {
        AddWorkspace(context);
        context.Entries.RemoveRange(context.Entries);
        context.EntryTypes.RemoveRange(context.EntryTypes);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task GetAllAsync_ReturnsTypesAlphabetically()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        _ = AddWorkspace(context);
        context.EntryTypes.AddRange(
            new EntryType { WorldId = AddWorkspace(context).Id, Name = "Location", Description = "Places" },
            new EntryType { WorldId = AddWorkspace(context).Id, Name = "Faction", Description = "Groups" });
        await context.SaveChangesAsync();

        EntryTypeService service = CreateService(context);
        var result = (await service.GetAllAsync()).ToList();

        Assert.Equal(new[] { "Faction", "Location" }, result.Select(t => t.Name));
    }

    [Fact]
    public async Task ExistsAsync_ReturnsTrueForExistingTypeAndFalseOtherwise()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        _ = AddWorkspace(context);
        EntryType type = new() { WorldId = AddWorkspace(context).Id, Name = "Faction" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();

        EntryTypeService service = CreateService(context);

        Assert.True(await service.ExistsAsync(type.Id));
        Assert.False(await service.ExistsAsync(999));
    }

    [Fact]
    public async Task GetAllWithCountAsync_ReturnsEntryCounts()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType faction = new() { WorldId = AddWorkspace(context).Id, Name = "Faction" };
        EntryType location = new() { WorldId = AddWorkspace(context).Id, Name = "Location" };
        context.EntryTypes.AddRange(faction, location);
        await context.SaveChangesAsync();
        World world = AddWorkspace(context);
        context.Entries.AddRange(
            NewEntry(world, faction, "One", "Summary"),
            NewEntry(world, faction, "Two", "Summary"),
            NewEntry(world, location, "Three", "Summary"));
        await context.SaveChangesAsync();
        World otherWorld = TestData.AddUserWithWorld(context, "other-count-user");
        TestData.AddEntry(context, otherWorld.Id, "other-count-user", "Hidden");

        EntryTypeService service = CreateService(context);
        var result = (await service.GetAllWithCountAsync()).ToList();

        Assert.Equal(2, result.Single(t => t.Name == "Faction").EntriesCount);
        Assert.Equal(1, result.Single(t => t.Name == "Location").EntriesCount);
    }

    [Fact]
    public async Task GetAllWithCountAsync_EmptyTypeHasZeroCount()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        context.EntryTypes.Add(new EntryType { WorldId = AddWorkspace(context).Id, Name = "Artifact", Description = "Objects" });
        await context.SaveChangesAsync();
        _ = AddWorkspace(context);

        EntryTypeService service = CreateService(context);
        var result = (await service.GetAllWithCountAsync()).Single();

        Assert.Equal(0, result.EntriesCount);
    }

    [Fact]
    public async Task GetDetailsAsync_ReturnsTypeWithAlphabeticalEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType type = new() { WorldId = AddWorkspace(context).Id, Name = "Location", Description = "Places" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();
        World world = AddWorkspace(context);
        context.Entries.AddRange(
            NewEntry(world, type, "Zephyr Keep", "Summary Z"),
            NewEntry(world, type, "Amber City", "Summary A"));
        await context.SaveChangesAsync();

        EntryTypeService service = CreateService(context);
        EntryTypeDetailsViewModel? result = await service.GetDetailsAsync(type.Id);

        Assert.NotNull(result);
        Assert.Equal("Location", result.Name);
        Assert.Equal("Places", result.Description);
        Assert.Equal(new[] { "Amber City", "Zephyr Keep" }, result.Entries.Select(e => e.Name));
        Assert.All(result.Entries, entry => Assert.Equal("Location", entry.EntryTypeName));
    }

    [Fact]
    public async Task GetDetailsAsync_MissingTypeReturnsNull()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        EntryTypeService service = CreateService(context);

        Assert.Null(await service.GetDetailsAsync(999));
    }

    [Fact]
    public async Task GetDetailsAsync_EmptyTypeReturnsEmptyEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType type = new() { WorldId = AddWorkspace(context).Id, Name = "Event" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();

        EntryTypeService service = CreateService(context);
        EntryTypeDetailsViewModel? result = await service.GetDetailsAsync(type.Id);

        Assert.NotNull(result);
        Assert.Empty(result.Entries);
    }
}
