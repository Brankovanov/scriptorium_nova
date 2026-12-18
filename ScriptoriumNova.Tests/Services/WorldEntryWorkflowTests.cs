using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldEntryWorkflowTests : IDisposable
{
    private const string UserId = "world-entry-user";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static EntryService CreateService(ApplicationDbContext context, string userId = UserId) =>
        new(context, TestData.CurrentUser(userId), new WorldAccessService(context, TestData.CurrentUser(userId)));

    private static EntryFormViewModel Form(int worldId, string name = "A character", int entryTypeId = 1) => new()
    {
        WorldId = worldId,
        EntryTypeId = entryTypeId,
        Name = name,
        Summary = "A character in this world."
    };

    [Fact]
    public async Task CreateAsync_PersistsSelectedWorldInsteadOfFirstOwnedWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUserWithWorld(context, UserId, "First world");
        World selected = TestData.AddWorld(context, UserId, "Selected world");

        int id = await CreateService(context).CreateAsync(Form(selected.Id,
            entryTypeId: selected.EntryTypes.Single(type => type.Name == "Faction").Id));

        await using ApplicationDbContext verify = factory.CreateContext();
        Entry entry = await verify.Entries.SingleAsync(e => e.Id == id);
        Assert.Equal(selected.Id, entry.WorldId);
        Assert.Equal(UserId, entry.CreatedById);
    }

    [Fact]
    public async Task EntryReadModels_ExposeTheirWorldOnEverySurface()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, UserId, "Visible world");
        Entry entry = TestData.AddEntry(context, world.Id, UserId);
        entry.Status = EntryStatus.Canon;
        await context.SaveChangesAsync();
        EntryService service = CreateService(context);

        EntryListItemViewModel card = Assert.Single((await service.GetPagedAsync(new EntryQuery())).Items);
        EntryListItemViewModel recent = Assert.Single(await service.GetRecentAsync(3));
        var details = await service.GetDetailsAsync(entry.Id);
        var edit = await service.GetForEditAsync(entry.Id);
        var delete = await service.GetForDeleteAsync(entry.Id);
        var type = await new EntryTypeService(context, TestData.CurrentUser(UserId)).GetDetailsAsync(entry.EntryTypeId);
        var preview = await new WorldService(context, TestData.CurrentUser(UserId),
            new WorldAccessService(context, TestData.CurrentUser(UserId))).GetDetailsAsync(world.Id);
        EntryListItemViewModel typeCard = Assert.Single(type!.Entries);

        foreach (EntryListItemViewModel item in new[] { card, recent, typeCard })
        {
            Assert.Equal(world.Id, item.WorldId);
            Assert.Equal(world.Name, item.WorldName);
            Assert.Equal(EntryStatus.Canon, item.Status);
        }
        Assert.Equal(world.Id, details!.WorldId);
        Assert.Equal(world.Name, details.WorldName);
        Assert.Equal(EntryStatus.Canon, details.Status);
        Assert.Equal(world.Id, edit!.WorldId);
        Assert.Equal(EntryStatus.Canon, edit.Status);
        Assert.Equal(EntryStatus.Canon, Assert.Single(preview.Entries).Status);
        Assert.Equal(world.Id, delete!.WorldId);
        Assert.Equal(world.Name, delete.WorldName);
    }

    [Fact]
    public async Task WorldFilter_AppliesBeforeCountingAndPaging_AndCombinesWithOtherFilters()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, UserId, "First");
        World second = TestData.AddWorld(context, UserId, "Second");
        TestData.AddEntry(context, first.Id, UserId, "North A");
        TestData.AddEntry(context, second.Id, UserId, "North A");
        TestData.AddEntry(context, second.Id, UserId, "North B");
        TestData.AddEntry(context, second.Id, UserId, "South");

        var result = await CreateService(context).GetPagedAsync(new EntryQuery
        {
            WorldId = second.Id,
            SearchTerm = "north",
            EntryTypeId = second.EntryTypes.Single(type => type.Name == "Faction").Id,
            PageSize = 1,
            Page = 2
        });

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
        EntryListItemViewModel entry = Assert.Single(result.Items);
        Assert.Equal("North B", entry.Name);
        Assert.Equal(second.Id, entry.WorldId);
    }

    [Fact]
    public async Task WorldFilter_AllowsEmptyWorldButRejectsInaccessibleWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World own = TestData.AddUserWithWorld(context, UserId);
        World other = TestData.AddUserWithWorld(context, "other");
        EntryService service = CreateService(context);

        Assert.Empty((await service.GetPagedAsync(new EntryQuery { WorldId = own.Id })).Items);
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetPagedAsync(new EntryQuery { WorldId = other.Id }));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetPagedAsync(new EntryQuery { WorldId = int.MaxValue }));
    }

    [Fact]
    public async Task DuplicateCheck_UsesDestinationWorldAndExcludesOnlyCurrentEntry()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, UserId);
        World second = TestData.AddWorld(context, UserId, "Second");
        Entry entry = TestData.AddEntry(context, first.Id, UserId, "Shared name");
        EntryService service = CreateService(context);

        int firstTypeId = first.EntryTypes.Single(type => type.Name == "Faction").Id;
        int secondTypeId = second.EntryTypes.Single(type => type.Name == "Faction").Id;
        Assert.True(await service.NameExistsInTypeAsync(" SHARED NAME ", firstTypeId, first.Id));
        Assert.False(await service.NameExistsInTypeAsync("Shared name", secondTypeId, second.Id, entry.Id));
        TestData.AddEntry(context, second.Id, UserId, "Shared name");
        Assert.True(await service.NameExistsInTypeAsync("Shared name", secondTypeId, second.Id, entry.Id));
        Assert.False(await service.NameExistsInTypeAsync("Shared name", 1, first.Id, entry.Id));
    }

    [Fact]
    public async Task EditAsync_MovesEntryAndNotesToWritableDestination()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, UserId);
        World destination = TestData.AddUserWithWorld(context, "destination-owner");
        TestData.AddMember(context, destination.Id, UserId, WorldRole.Author);
        Entry entry = TestData.AddEntry(context, first.Id, UserId);
        context.Notes.Add(new Note { EntryId = entry.Id, AuthorId = UserId, Title = "A note", Text = "Note text" });
        await context.SaveChangesAsync();

        EntryFormViewModel edit = Form(destination.Id, entry.Name,
            destination.EntryTypes.Single(type => type.Name == "Faction").Id);
        edit.RowVersion = entry.RowVersion;
        Assert.True(await CreateService(context).EditAsync(entry.Id, edit));

        await using ApplicationDbContext verify = factory.CreateContext();
        Assert.Equal(destination.Id, (await verify.Entries.SingleAsync(e => e.Id == entry.Id)).WorldId);
        Assert.Equal(entry.Id, (await verify.Notes.SingleAsync()).EntryId);
        var service = CreateService(verify);
        Assert.Empty((await service.GetPagedAsync(new EntryQuery { WorldId = first.Id })).Items);
        Assert.Single((await service.GetPagedAsync(new EntryQuery { WorldId = destination.Id })).Items);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Writes_RejectReaderOrNonMemberDestinationWithoutMutatingEntry(bool isReader)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World own = TestData.AddUserWithWorld(context, UserId);
        World destination = TestData.AddUserWithWorld(context, "other");
        if (isReader)
        {
            TestData.AddMember(context, destination.Id, UserId, WorldRole.Reader);
        }
        Entry entry = TestData.AddEntry(context, own.Id, UserId);
        EntryService service = CreateService(context);
        Type expected = isReader ? typeof(ForbiddenException) : typeof(NotFoundException);

        Assert.IsType(expected, await Record.ExceptionAsync(() => service.CreateAsync(Form(destination.Id))));
        Assert.IsType(expected, await Record.ExceptionAsync(() => service.EditAsync(entry.Id, Form(destination.Id))));
        Assert.IsType(expected, await Record.ExceptionAsync(() => service.NameExistsInTypeAsync(entry.Name, 1, destination.Id)));

        await using ApplicationDbContext verify = factory.CreateContext();
        Assert.Equal(own.Id, (await verify.Entries.SingleAsync()).WorldId);
    }

    [Fact]
    public async Task EditAsync_CannotMoveEntryFromReadOnlySourceToOwnedWorld()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World own = TestData.AddUserWithWorld(context, UserId);
        World source = TestData.AddUserWithWorld(context, "other");
        TestData.AddMember(context, source.Id, UserId, WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, source.Id, "other");

        Assert.False(await CreateService(context).EditAsync(entry.Id, Form(own.Id)));
        await context.Entry(entry).ReloadAsync();
        Assert.Equal(source.Id, entry.WorldId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public async Task CreateAsync_RejectsMissingWorldRatherThanChoosingDefault(int worldId)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUserWithWorld(context, UserId);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateService(context).CreateAsync(Form(worldId)));
        Assert.False(await context.Entries.AnyAsync());
    }
}
