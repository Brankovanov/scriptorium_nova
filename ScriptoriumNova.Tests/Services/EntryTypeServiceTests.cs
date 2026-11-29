using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryTypeServiceTests : IDisposable
{
    private readonly Infrastructure.TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private async Task ClearEntryTypesAsync(ApplicationDbContext context)
    {
        context.Entries.RemoveRange(context.Entries);
        context.EntryTypes.RemoveRange(context.EntryTypes);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task GetAllAsync_ReturnsTypesAlphabetically()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        context.EntryTypes.AddRange(
            new EntryType { Name = "Location", Description = "Places" },
            new EntryType { Name = "Faction", Description = "Groups" });
        await context.SaveChangesAsync();

        EntryTypeService service = new(context);
        var result = (await service.GetAllAsync()).ToList();

        Assert.Equal(new[] { "Faction", "Location" }, result.Select(t => t.Name));
    }

    [Fact]
    public async Task ExistsAsync_ReturnsTrueForExistingTypeAndFalseOtherwise()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType type = new() { Name = "Faction" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();

        EntryTypeService service = new(context);

        Assert.True(await service.ExistsAsync(type.Id));
        Assert.False(await service.ExistsAsync(999));
    }

    [Fact]
    public async Task GetAllWithCountAsync_ReturnsEntryCounts()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType faction = new() { Name = "Faction" };
        EntryType location = new() { Name = "Location" };
        context.EntryTypes.AddRange(faction, location);
        await context.SaveChangesAsync();
        context.Entries.AddRange(
            new Entry { Name = "One", Summary = "Summary", EntryTypeId = faction.Id },
            new Entry { Name = "Two", Summary = "Summary", EntryTypeId = faction.Id },
            new Entry { Name = "Three", Summary = "Summary", EntryTypeId = location.Id });
        await context.SaveChangesAsync();

        EntryTypeService service = new(context);
        var result = (await service.GetAllWithCountAsync()).ToList();

        Assert.Equal(2, result.Single(t => t.Name == "Faction").EntriesCount);
        Assert.Equal(1, result.Single(t => t.Name == "Location").EntriesCount);
    }

    [Fact]
    public async Task GetAllWithCountAsync_EmptyTypeHasZeroCount()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        context.EntryTypes.Add(new EntryType { Name = "Artifact", Description = "Objects" });
        await context.SaveChangesAsync();

        EntryTypeService service = new(context);
        var result = (await service.GetAllWithCountAsync()).Single();

        Assert.Equal(0, result.EntriesCount);
    }

    [Fact]
    public async Task GetDetailsAsync_ReturnsTypeWithAlphabeticalEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType type = new() { Name = "Location", Description = "Places" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();
        context.Entries.AddRange(
            new Entry { Name = "Zephyr Keep", Summary = "Summary Z", EntryTypeId = type.Id },
            new Entry { Name = "Amber City", Summary = "Summary A", EntryTypeId = type.Id });
        await context.SaveChangesAsync();

        EntryTypeService service = new(context);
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
        EntryTypeService service = new(context);

        Assert.Null(await service.GetDetailsAsync(999));
    }

    [Fact]
    public async Task GetDetailsAsync_EmptyTypeReturnsEmptyEntries()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        await ClearEntryTypesAsync(context);
        EntryType type = new() { Name = "Event" };
        context.EntryTypes.Add(type);
        await context.SaveChangesAsync();

        EntryTypeService service = new(context);
        EntryTypeDetailsViewModel? result = await service.GetDetailsAsync(type.Id);

        Assert.NotNull(result);
        Assert.Empty(result.Entries);
    }
}
