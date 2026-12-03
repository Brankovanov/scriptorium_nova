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
	[Fact]
	public async Task Index_PassesTheQueryToTheServiceAndBuildsTheModel()
	{
		IEntryService entryService = Substitute.For<IEntryService>();
		IEntryTypeService entryTypeService = Substitute.For<IEntryTypeService>();
		PagedResult<EntryListItemViewModel> paged = new()
		{
			Items = new List<EntryListItemViewModel>(),
			Page = 2,
			PageSize = 6,
			TotalCount = 8
		};
		entryService.GetPagedAsync(Arg.Any<EntryQuery>()).Returns(paged);
		entryTypeService.GetAllAsync().Returns(new List<EntryTypeSelectViewModel>());

		EntriesController controller = new(entryService, entryTypeService);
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
}