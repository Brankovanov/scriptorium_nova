using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Scriptorium_Nova.Web.Areas.Admin.Controllers;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace ScriptoriumNova.Tests.Controllers;

internal static class ControllerTestExtensions
{
	public static T WithTempData<T>(this T controller) where T : Controller
	{
		controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>());

		return controller;
	}
}

public class AdminDashboardControllerTests
{
	[Fact]
	public async Task Index_ReturnsTheSummary()
	{
		IAdminDashboardService service = Substitute.For<IAdminDashboardService>();
		AdminDashboardViewModel summary = new() { UsersCount = 3 };
		service.GetSummaryAsync().Returns(summary);
		DashboardController controller = new(service);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

		Assert.Same(summary, result.Model);
	}
}

public class AdminUsersControllerTests
{
	private readonly IAdminUserService service = Substitute.For<IAdminUserService>();
	private readonly UsersController controller;

	public AdminUsersControllerTests()
	{
		controller = new UsersController(service).WithTempData();
	}

	[Fact]
	public async Task Index_ReturnsTheUsers()
	{
		List<AdminUserListItemViewModel> users = new() { new AdminUserListItemViewModel { Id = "u1" } };
		service.GetUsersAsync().Returns(users);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

		Assert.Same(users, result.Model);
	}

	[Fact]
	public async Task Lock_Success_SetsASuccessMessageAndRedirects()
	{
		service.LockAsync("u1").Returns(ServiceResult.Success());

		IActionResult result = await controller.Lock("u1");

		Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
		Assert.NotNull(controller.TempData["Success"]);
		Assert.Null(controller.TempData["Error"]);
	}

	[Fact]
	public async Task Lock_Failure_SetsTheErrorMessage()
	{
		service.LockAsync("u1").Returns(ServiceResult.Failure("You cannot lock your own account."));

		await controller.Lock("u1");

		Assert.Equal("You cannot lock your own account.", controller.TempData["Error"]);
	}

	[Fact]
	public async Task Unlock_CallsTheService()
	{
		service.UnlockAsync("u1").Returns(ServiceResult.Success());

		await controller.Unlock("u1");

		await service.Received(1).UnlockAsync("u1");
	}

	[Fact]
	public async Task MakeAdministrator_AsksForTheRoleToBeGranted()
	{
		service.SetAdministratorAsync("u1", true).Returns(ServiceResult.Success());

		await controller.MakeAdministrator("u1");

		await service.Received(1).SetAdministratorAsync("u1", true);
	}

	[Fact]
	public async Task RemoveAdministrator_AsksForTheRoleToBeRemoved()
	{
		service.SetAdministratorAsync("u1", false).Returns(ServiceResult.Success());

		await controller.RemoveAdministrator("u1");

		await service.Received(1).SetAdministratorAsync("u1", false);
	}
}

public class AdminWorldsControllerTests
{
	private readonly IAdminWorldService service = Substitute.For<IAdminWorldService>();
	private readonly Scriptorium_Nova.Web.Areas.Admin.Controllers.WorldsController controller;

	public AdminWorldsControllerTests()
	{
		controller = new Scriptorium_Nova.Web.Areas.Admin.Controllers.WorldsController(service).WithTempData();
	}

	[Fact]
	public async Task Index_ReturnsAllWorlds()
	{
		List<AdminWorldListItemViewModel> worlds = new() { new AdminWorldListItemViewModel { Id = 1, Name = "World" } };
		service.GetAllAsync().Returns(worlds);

		ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

		Assert.Same(worlds, result.Model);
	}

	[Fact]
	public async Task DeleteConfirmed_Failure_SetsTheErrorMessage()
	{
		service.DeleteAsync(1).Returns(ServiceResult.Failure("This is the only world its owner has, so it cannot be deleted."));

		await controller.DeleteConfirmed(1);

		Assert.NotNull(controller.TempData["Error"]);
	}

	[Fact]
	public async Task DeleteConfirmed_Success_RedirectsToTheList()
	{
		service.DeleteAsync(1).Returns(ServiceResult.Success());

		IActionResult result = await controller.DeleteConfirmed(1);

		Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
		Assert.NotNull(controller.TempData["Success"]);
	}
}