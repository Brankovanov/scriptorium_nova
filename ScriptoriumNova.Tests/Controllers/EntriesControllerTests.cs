using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace ScriptoriumNova.Tests.Controllers;

public class EntriesControllerTests
{
    private readonly IEntryService entryService = Substitute.For<IEntryService>();
    private readonly IEntryTypeService entryTypeService = Substitute.For<IEntryTypeService>();
    private readonly EntriesController controller;

    public EntriesControllerTests()
    {
        controller = new EntriesController(entryService, entryTypeService);
    }

    private static EntryFormViewModel ValidForm() => new()
    {
        Name = "North Watch",
        Summary = "A long enough summary.",
        EntryTypeId = 1
    };

    private static List<EntryTypeSelectViewModel> Types() => new()
    {
        new EntryTypeSelectViewModel { Id = 1, Name = "Faction" }
    };

    [Fact]
    public async Task Index_PassesTheQueryToTheServiceAndBuildsTheModel()
    {
        PagedResult<EntryListItemViewModel> paged = new()
        {
            Items = new List<EntryListItemViewModel>(),
            Page = 2,
            PageSize = 6,
            TotalCount = 8
        };
        entryService.GetPagedAsync(Arg.Any<EntryQuery>()).Returns(paged);
        entryTypeService.GetAllAsync().Returns(new List<EntryTypeSelectViewModel>());
        EntryQuery query = new()
        {
            SearchTerm = "north",
            EntryTypeId = 3,
            Sort = EntrySortOrder.Newest,
            Page = 2
        };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(query));

        EntryIndexViewModel model = Assert.IsType<EntryIndexViewModel>(result.Model);
        Assert.Same(paged, model.Entries);
        Assert.Equal("north", model.SearchTerm);
        Assert.Equal(3, model.EntryTypeId);
        Assert.Equal(EntrySortOrder.Newest, model.Sort);
        await entryService.Received(1).GetPagedAsync(query);
    }

    [Fact]
    public async Task Details_UnknownEntry_ReturnsNotFound()
    {
        entryService.GetDetailsAsync(1).Returns((EntryDetailsViewModel?)null);

        Assert.IsType<NotFoundResult>(await controller.Details(1));
    }

    [Fact]
    public async Task Details_ExistingEntry_ReturnsTheModel()
    {
        EntryDetailsViewModel details = new() { Id = 1, Name = "North Watch", Summary = "A summary.", EntryTypeName = "Faction" };
        entryService.GetDetailsAsync(1).Returns(details);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Details(1));

        Assert.Same(details, result.Model);
    }

    [Fact]
    public async Task Create_Get_BuildsTheFormWithTheTypeList()
    {
        entryTypeService.GetAllAsync().Returns(Types());

        ViewResult result = Assert.IsType<ViewResult>(await controller.Create());

        EntryFormViewModel model = Assert.IsType<EntryFormViewModel>(result.Model);
        Assert.Single(model.EntryTypes);
    }

    [Fact]
    public async Task Create_Post_InvalidModel_RefillsTheTypeListAndDoesNotSave()
    {
        entryTypeService.GetAllAsync().Returns(Types());
        controller.ModelState.AddModelError("Name", "Please enter a name.");
        EntryFormViewModel form = ValidForm();

        ViewResult result = Assert.IsType<ViewResult>(await controller.Create(form));

        Assert.Same(form, result.Model);
        Assert.Single(form.EntryTypes);
        await entryService.DidNotReceive().CreateAsync(Arg.Any<EntryFormViewModel>());
    }

    [Fact]
    public async Task Create_Post_UnknownType_AddsAnErrorOnTheTypeField()
    {
        entryTypeService.ExistsAsync(1).Returns(false);
        entryTypeService.GetAllAsync().Returns(Types());

        IActionResult result = await controller.Create(ValidForm());

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(EntryFormViewModel.EntryTypeId)));
        await entryService.DidNotReceive().CreateAsync(Arg.Any<EntryFormViewModel>());
    }

    [Fact]
    public async Task Create_Post_DuplicateName_AddsAnErrorOnTheNameField()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1).Returns(true);
        entryTypeService.GetAllAsync().Returns(Types());

        IActionResult result = await controller.Create(ValidForm());

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(EntryFormViewModel.Name)));
        await entryService.DidNotReceive().CreateAsync(Arg.Any<EntryFormViewModel>());
    }

    [Fact]
    public async Task Create_Post_ValidModel_CreatesTheEntryAndRedirectsToIt()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1).Returns(false);
        entryService.CreateAsync(Arg.Any<EntryFormViewModel>()).Returns(7);

        IActionResult result = await controller.Create(ValidForm());

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal(7, redirect.RouteValues!["id"]);
    }

    [Fact]
    public async Task Edit_Get_UnknownEntry_ReturnsNotFound()
    {
        entryService.GetForEditAsync(4).Returns((EntryFormViewModel?)null);

        Assert.IsType<NotFoundResult>(await controller.Edit(4));
    }

    [Fact]
    public async Task Edit_Post_DuplicateName_ExcludesTheEntryItself()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1, 4).Returns(true);
        entryTypeService.GetAllAsync().Returns(Types());

        IActionResult result = await controller.Edit(4, ValidForm());

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(EntryFormViewModel.Name)));
        await entryService.DidNotReceive().EditAsync(Arg.Any<int>(), Arg.Any<EntryFormViewModel>());
    }

    [Fact]
    public async Task Edit_Post_EntryNotEditable_ReturnsNotFound()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1, 4).Returns(false);
        entryService.EditAsync(4, Arg.Any<EntryFormViewModel>()).Returns(false);

        Assert.IsType<NotFoundResult>(await controller.Edit(4, ValidForm()));
    }

    [Fact]
    public async Task Edit_Post_ValidModel_RedirectsToTheEntry()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1, 4).Returns(false);
        entryService.EditAsync(4, Arg.Any<EntryFormViewModel>()).Returns(true);

        IActionResult result = await controller.Edit(4, ValidForm());

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal(4, redirect.RouteValues!["id"]);
    }

    [Fact]
    public async Task Delete_Get_UnknownEntry_ReturnsNotFound()
    {
        entryService.GetForDeleteAsync(4).Returns((EntryDeleteViewModel?)null);

        Assert.IsType<NotFoundResult>(await controller.Delete(4));
    }
}