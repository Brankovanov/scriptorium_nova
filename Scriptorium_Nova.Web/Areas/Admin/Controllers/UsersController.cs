using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

public class UsersController : AdminController
{
	private readonly IAdminUserService userService;

	public UsersController(IAdminUserService userService)
	{
		this.userService = userService;
	}

	[HttpGet]
	public async Task<IActionResult> Index()
	{
		return View(await userService.GetUsersAsync());
	}

	[HttpPost]
	public async Task<IActionResult> Lock(string id) =>
		RedirectWithResult(await userService.LockAsync(id), "The user was locked.");

	[HttpPost]
	public async Task<IActionResult> Unlock(string id) =>
		RedirectWithResult(await userService.UnlockAsync(id), "The user was unlocked.");

	[HttpPost]
	public async Task<IActionResult> MakeAdministrator(string id) =>
		RedirectWithResult(await userService.SetAdministratorAsync(id, true), "The user is now an administrator.");

	[HttpPost]
	public async Task<IActionResult> RemoveAdministrator(string id) =>
		RedirectWithResult(await userService.SetAdministratorAsync(id, false), "The administrator role was removed.");
}