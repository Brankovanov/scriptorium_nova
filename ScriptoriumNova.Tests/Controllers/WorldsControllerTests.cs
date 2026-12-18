using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace ScriptoriumNova.Tests.Controllers;

public class WorldsControllerTests
{
	private readonly IWorldService worldService = Substitute.For<IWorldService>();
	private readonly WorldsController controller;

	public WorldsControllerTests()
	{
		controller = new WorldsController(worldService);
	}

	private static WorldFormViewModel Form() => new() { Name = "The Ashen Marches", Description = "A frontier." };

	[Fact]
	public async Task Index_ReturnsTheUsersWorlds()
	{
		List<WorldListItemViewModel> worlds = new() { new WorldListItemViewModel { Id = 1, Name = "World" } };
		worldService.GetMineAsync().Returns(worlds);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

		Assert.Same(worlds, result.Model);
	}

	[Fact]
	public async Task Details_ReturnsTheServiceModel()
	{
		WorldDetailsViewModel details = new() { Id = 3, Name = "World", OwnerName = "Owner" };
		worldService.GetDetailsAsync(3).Returns(details);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Details(3));

		Assert.Same(details, result.Model);
	}

	[Fact]
	public void Create_Get_ReturnsAnEmptyForm()
	{
		ViewResult result = Assert.IsType<ViewResult>(controller.Create());

		Assert.IsType<WorldFormViewModel>(result.Model);
	}

	[Fact]
	public async Task Create_Post_InvalidModel_ReturnsTheFormWithoutSaving()
	{
		controller.ModelState.AddModelError("Name", "Please enter a name.");
		WorldFormViewModel form = Form();

		ViewResult result = Assert.IsType<ViewResult>(await controller.Create(form));

		Assert.Same(form, result.Model);
		await worldService.DidNotReceive().CreateAsync(Arg.Any<WorldFormViewModel>());
	}

	[Fact]
	public async Task Create_Post_ValidModel_CreatesAndRedirectsToTheNewWorld()
	{
		worldService.CreateAsync(Arg.Any<WorldFormViewModel>()).Returns(7);

		IActionResult result = await controller.Create(Form());

		RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
		Assert.Equal("Details", redirect.ActionName);
		Assert.Equal(7, redirect.RouteValues!["id"]);
	}

	[Fact]
	public async Task Edit_Post_InvalidModel_ReturnsTheFormWithoutSaving()
	{
		controller.ModelState.AddModelError("Name", "Please enter a name.");
		worldService.GetForEditAsync(3).Returns(new WorldFormViewModel { Slug = "world", ShareToken = "secret" });

		ViewResult result = Assert.IsType<ViewResult>(await controller.Edit(3, Form()));

		WorldFormViewModel form = Assert.IsType<WorldFormViewModel>(result.Model);
		Assert.Equal("world", form.Slug);
		Assert.Equal("secret", form.ShareToken);
		await worldService.DidNotReceive().EditAsync(Arg.Any<int>(), Arg.Any<WorldFormViewModel>());
	}

	[Fact]
	public async Task Edit_Post_ValidModel_SavesAndRedirectsToTheWorld()
	{
		WorldFormViewModel form = Form();

		IActionResult result = await controller.Edit(3, form);

		RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
		Assert.Equal("Details", redirect.ActionName);
		Assert.Equal(3, redirect.RouteValues!["id"]);
		await worldService.Received(1).EditAsync(3, form);
	}

	[Fact]
	public async Task DeleteConfirmed_DeletesAndRedirectsToTheList()
	{
		IActionResult result = await controller.DeleteConfirmed(3);

		RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
		Assert.Equal("Index", redirect.ActionName);
		await worldService.Received(1).DeleteAsync(3);
	}
}