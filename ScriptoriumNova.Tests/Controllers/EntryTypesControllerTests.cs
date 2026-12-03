using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace ScriptoriumNova.Tests.Controllers;

public class EntryTypesControllerTests
{
	private readonly IEntryTypeService entryTypeService = Substitute.For<IEntryTypeService>();
	private readonly EntryTypesController controller;

	public EntryTypesControllerTests()
	{
		controller = new EntryTypesController(entryTypeService);
	}

	[Fact]
	public async Task Index_ReturnsTheTypesWithCounts()
	{
		List<EntryTypeListItemViewModel> types = new() { new EntryTypeListItemViewModel { Id = 1, Name = "Faction" } };
		entryTypeService.GetAllWithCountAsync().Returns(types);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

		Assert.Same(types, result.Model);
	}

	[Fact]
	public async Task Details_UnknownType_ReturnsNotFound()
	{
		entryTypeService.GetDetailsAsync(9).Returns((EntryTypeDetailsViewModel?)null);

		Assert.IsType<NotFoundResult>(await controller.Details(9));
	}

	[Fact]
	public async Task Details_ExistingType_ReturnsTheModel()
	{
		EntryTypeDetailsViewModel details = new() { Id = 1, Name = "Faction" };
		entryTypeService.GetDetailsAsync(1).Returns(details);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Details(1));

		Assert.Same(details, result.Model);
	}
}