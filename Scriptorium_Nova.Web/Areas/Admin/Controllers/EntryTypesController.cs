using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

public class EntryTypesController : AdminController
{
	private readonly IAdminEntryTypeService entryTypeService;

	public EntryTypesController(IAdminEntryTypeService entryTypeService)
	{
		this.entryTypeService = entryTypeService;
	}

	[HttpGet]
	public async Task<IActionResult> Index()
	{
		return View(await entryTypeService.GetAllAsync());
	}

	[HttpGet]
	public IActionResult Create()
	{
		return View(new AdminEntryTypeFormViewModel());
	}

	[HttpPost]
	public async Task<IActionResult> Create(AdminEntryTypeFormViewModel model)
	{
		if (!ModelState.IsValid)
		{
			return View(model);
		}

		ServiceResult result = await entryTypeService.CreateAsync(model);

		if (!result.Succeeded)
		{
			ModelState.AddModelError(nameof(model.Name), result.Error!);
			return View(model);
		}

		TempData["Success"] = $"Entry type '{model.Name.Trim()}' was created.";

		return RedirectToAction(nameof(Index));
	}

	[HttpGet]
	public async Task<IActionResult> Edit(int id)
	{
		return View(await entryTypeService.GetForEditAsync(id));
	}

	[HttpPost]
	public async Task<IActionResult> Edit(int id, AdminEntryTypeFormViewModel model)
	{
		if (!ModelState.IsValid)
		{
			return View(model);
		}

		ServiceResult result = await entryTypeService.EditAsync(id, model);

		if (!result.Succeeded)
		{
			ModelState.AddModelError(nameof(model.Name), result.Error!);
			return View(model);
		}

		TempData["Success"] = $"Entry type '{model.Name.Trim()}' was saved.";

		return RedirectToAction(nameof(Index));
	}

	[HttpGet]
	public async Task<IActionResult> Delete(int id)
	{
		return View(await entryTypeService.GetForDeleteAsync(id));
	}

	[HttpPost]
	public async Task<IActionResult> DeleteConfirmed(int id) =>
		RedirectWithResult(await entryTypeService.DeleteAsync(id), "The entry type was deleted.");
}