using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace ScriptoriumNova.Tests.Controllers;

public class EntriesControllerTests
{
    private readonly IEntryService entryService = Substitute.For<IEntryService>();
    private readonly IEntryTypeService entryTypeService = Substitute.For<IEntryTypeService>();
    private readonly IWorldService worldService = Substitute.For<IWorldService>();
    private readonly IActiveWorldService activeWorld = Substitute.For<IActiveWorldService>();
    private readonly IRelationshipService relationshipService = Substitute.For<IRelationshipService>();
    private readonly IContentRenderingService contentRenderingService = Substitute.For<IContentRenderingService>();
    private readonly IEntryMediaService entryMediaService = Substitute.For<IEntryMediaService>();
    private readonly ICustomAttributeService customAttributes = Substitute.For<ICustomAttributeService>();
    private readonly EntriesController controller;

    public EntriesControllerTests()
    {
        worldService.GetMineAsync().Returns(new[]
        {
            new WorldListItemViewModel { Id = 2, Name = "World", Role = WorldRole.Owner }
        });
        entryTypeService.GetAllAsync().Returns(Types());
        relationshipService.GetForEntryAsync(Arg.Any<int>()).Returns(Array.Empty<EntryRelationshipViewModel>());
        relationshipService.GetAddOptionsAsync(Arg.Any<int>()).Returns(Array.Empty<EntryRelationshipTypeOptionViewModel>());
        entryMediaService.GetForEntryAsync(Arg.Any<int>(), Arg.Any<int>()).Returns(Array.Empty<EntryMediaViewModel>());
        customAttributes.GetDisplayAsync(Arg.Any<int>()).Returns(Array.Empty<EntryAttributeInputViewModel>());
        customAttributes.GetInputsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int?>()).Returns(Array.Empty<EntryAttributeInputViewModel>());
        customAttributes.SaveAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyList<EntryAttributeInputViewModel>>())
            .Returns(ServiceResult.Success());
        controller = new EntriesController(entryService, entryTypeService, worldService,
            new WorldNavigationService(worldService), activeWorld, relationshipService, contentRenderingService, entryMediaService, customAttributes);
    }

    private static EntryFormViewModel ValidForm() => new()
    {
        Name = "North Watch",
        Summary = "A long enough summary.",
        EntryTypeId = 1,
        WorldId = 2,
        RowVersion = Guid.NewGuid()
    };

    private static List<EntryTypeSelectViewModel> Types() => new()
    {
        new EntryTypeSelectViewModel { Id = 1, Name = "Faction", WorldId = 2, WorldName = "World" }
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
            Tag = "ancient",
            Status = EntryStatus.Canon,
            EntryTypeId = 3,
            WorldId = 2,
            Sort = EntrySortOrder.Newest,
            Page = 2
        };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(query));

        EntryIndexViewModel model = Assert.IsType<EntryIndexViewModel>(result.Model);
        Assert.Same(paged, model.Entries);
        Assert.Equal("north", model.SearchTerm);
        Assert.Equal("ancient", model.Tag);
        Assert.Equal(EntryStatus.Canon, model.Status);
        Assert.Equal(3, model.EntryTypeId);
        Assert.Equal(2, model.WorldId);
        Assert.Equal(2, Assert.Single(model.Worlds).Id);
        Assert.True(model.CanCreateEntry);
        Assert.Equal(EntrySortOrder.Newest, model.Sort);
        await activeWorld.DidNotReceive().GetActiveWorldIdAsync();
        await entryService.Received(1).GetPagedAsync(query);
    }

    [Fact]
    public async Task Index_WithoutWorldFilter_UsesRememberedWorld()
    {
        PagedResult<EntryListItemViewModel> paged = new();
        entryService.GetPagedAsync(Arg.Any<EntryQuery>()).Returns(paged);
        activeWorld.GetActiveWorldIdAsync().Returns(2);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(new EntryQuery()));

        EntryIndexViewModel model = Assert.IsType<EntryIndexViewModel>(result.Model);
        Assert.Equal(2, model.WorldId);
        Assert.False(model.AllWorlds);
        await entryService.Received(1).GetPagedAsync(Arg.Is<EntryQuery>(query => query.WorldId == 2));
    }

    [Fact]
    public async Task Index_ExplicitAllWorlds_DoesNotUseRememberedWorld()
    {
        PagedResult<EntryListItemViewModel> paged = new();
        entryService.GetPagedAsync(Arg.Any<EntryQuery>()).Returns(paged);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(new EntryQuery { AllWorlds = true }));

        EntryIndexViewModel model = Assert.IsType<EntryIndexViewModel>(result.Model);
        Assert.Null(model.WorldId);
        Assert.True(model.AllWorlds);
        await activeWorld.DidNotReceive().GetActiveWorldIdAsync();
        await entryService.Received(1).GetPagedAsync(Arg.Is<EntryQuery>(query => query.WorldId == null));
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
        EntryDetailsViewModel details = new()
        {
            Id = 1,
            Name = "North Watch",
            Summary = "A summary.",
            Details = "**details**",
            WorldId = 2,
            EntryTypeName = "Faction"
        };
        entryService.GetDetailsAsync(1).Returns(details);
        contentRenderingService.RenderAsync(2, "**details**").Returns(Task.FromResult("<p><strong>details</strong></p>"));

        ViewResult result = Assert.IsType<ViewResult>(await controller.Details(1));

        Assert.Same(details, result.Model);
        Assert.Equal("<p><strong>details</strong></p>", details.RenderedDetails);
        await contentRenderingService.Received(1).RenderAsync(2, "**details**");
    }

    [Fact]
    public async Task DetailsFragment_RechecksDetailsAndReturnsTheRenderedPartial()
    {
        EntryDetailsViewModel details = new()
        {
            Id = 1,
            Name = "North Watch",
            Summary = "A summary.",
            Details = "details",
            WorldId = 2,
            EntryTypeName = "Faction",
            CanEdit = true
        };
        entryService.GetDetailsAsync(1).Returns(details);
        contentRenderingService.RenderAsync(2, "details").Returns(Task.FromResult("<p>details</p>"));

        PartialViewResult result = Assert.IsType<PartialViewResult>(await controller.DetailsFragment(1));

        Assert.Equal("_EntryDetailsFragment", result.ViewName);
        Assert.Same(details, result.Model);
        Assert.Equal("<p>details</p>", details.RenderedDetails);
        await entryService.Received(1).GetDetailsAsync(1);
        await relationshipService.Received(1).GetForEntryAsync(1);
        await relationshipService.Received(1).GetAddOptionsAsync(1);
    }

    [Fact]
    public async Task DetailsFragment_UnknownOrNoLongerAccessibleEntry_ReturnsNotFound()
    {
        entryService.GetDetailsAsync(1).Returns((EntryDetailsViewModel?)null);

        Assert.IsType<NotFoundResult>(await controller.DetailsFragment(1));

        await contentRenderingService.DidNotReceive().RenderAsync(Arg.Any<int>(), Arg.Any<string?>());
    }

    [Fact]
    public void DetailsFragment_DisablesCaching()
    {
        System.Reflection.MethodInfo method = typeof(EntriesController).GetMethod(nameof(EntriesController.DetailsFragment))!;
        ResponseCacheAttribute attribute = Assert.Single(method.GetCustomAttributes(typeof(ResponseCacheAttribute), true)
            .Cast<ResponseCacheAttribute>());

        Assert.True(attribute.NoStore);
        Assert.Equal(ResponseCacheLocation.None, attribute.Location);
    }

    [Fact]
    public async Task AddRelationship_Post_CreatesRelationshipAndRedirectsToSource()
    {
        IActionResult result = await controller.AddRelationship(1, 2, 3);

        RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal(1, redirect.RouteValues!["id"]);
        await relationshipService.Received(1).AddAsync(1, 2, 3);
    }

    [Fact]
    public async Task RemoveRelationship_Post_ReturnsNotFoundWhenRelationshipIsUnavailable()
    {
        relationshipService.RemoveAsync(9).Returns(false);

        Assert.IsType<NotFoundResult>(await controller.RemoveRelationship(1, 9));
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
        entryTypeService.GetAllAsync().Returns(new List<EntryTypeSelectViewModel>());

        IActionResult result = await controller.Create(ValidForm());

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(EntryFormViewModel.EntryTypeId)));
        await entryService.DidNotReceive().CreateAsync(Arg.Any<EntryFormViewModel>());
    }

    [Fact]
    public async Task Create_Post_DuplicateName_AddsAnErrorOnTheNameField()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1, 2).Returns(true);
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
        entryService.NameExistsInTypeAsync("North Watch", 1, 2).Returns(false);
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
        entryService.NameExistsInTypeAsync("North Watch", 1, 2, 4).Returns(true);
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
        entryService.NameExistsInTypeAsync("North Watch", 1, 2, 4).Returns(false);
        entryService.EditAsync(4, Arg.Any<EntryFormViewModel>()).Returns(false);

        Assert.IsType<NotFoundResult>(await controller.Edit(4, ValidForm()));
    }

    [Fact]
    public async Task Edit_Post_ConcurrencyConflict_ReturnsTheFormWithAHelpfulError()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1, 2, 4).Returns(false);
        entryService.EditAsync(4, Arg.Any<EntryFormViewModel>())
            .Returns<Task<bool>>(_ => throw new EntryConcurrencyException());

        ViewResult result = Assert.IsType<ViewResult>(await controller.Edit(4, ValidForm()));

        Assert.Contains("Reload the page and reapply", controller.ModelState[string.Empty]!.Errors.Single().ErrorMessage);
        Assert.NotNull(result.Model);
    }

    [Fact]
    public async Task Edit_Post_ValidModel_RedirectsToTheEntry()
    {
        entryTypeService.ExistsAsync(1).Returns(true);
        entryService.NameExistsInTypeAsync("North Watch", 1, 2, 4).Returns(false);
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

    [Fact]
    public async Task Create_Get_PreselectsWorldAndOffersOnlyWritableMemberships()
    {
        worldService.GetMineAsync().Returns(new[]
        {
            new WorldListItemViewModel { Id = 2, Name = "Owned", Role = WorldRole.Owner },
            new WorldListItemViewModel { Id = 3, Name = "Shared", Role = WorldRole.Author },
            new WorldListItemViewModel { Id = 4, Name = "Read only", Role = WorldRole.Reader }
        });

        ViewResult result = Assert.IsType<ViewResult>(await controller.Create(worldId: 3));
        EntryFormViewModel model = Assert.IsType<EntryFormViewModel>(result.Model);

        Assert.Equal(3, model.WorldId);
        Assert.Equal(new[] { 2, 3 }, model.Worlds.Select(w => w.Id));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 99)]
    [InlineData(true, 99)]
    public async Task Post_UnwritableWorld_AddsWorldErrorAndRetainsChoices(bool edit, int worldId)
    {
        entryTypeService.GetAllAsync().Returns(Types());
        EntryFormViewModel form = ValidForm();
        form.WorldId = worldId;

        IActionResult result = edit ? await controller.Edit(4, form) : await controller.Create(form);

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(form.WorldId)));
        Assert.Single(form.Worlds);
        Assert.Single(form.EntryTypes);
        await entryService.DidNotReceive().CreateAsync(Arg.Any<EntryFormViewModel>());
        await entryService.DidNotReceive().EditAsync(Arg.Any<int>(), Arg.Any<EntryFormViewModel>());
    }

    [Fact]
    public async Task Edit_Get_PreservesExistingWorldAndPopulatesChoices()
    {
        EntryFormViewModel form = ValidForm();
        entryService.GetForEditAsync(4).Returns(form);
        entryTypeService.GetAllAsync().Returns(Types());

        ViewResult result = Assert.IsType<ViewResult>(await controller.Edit(4));

        Assert.Same(form, result.Model);
        Assert.Equal(2, form.WorldId);
        Assert.Single(form.Worlds);
        Assert.Single(form.EntryTypes);
    }
}