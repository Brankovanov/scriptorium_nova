using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

public class EntryTypesController : AdminController
{
	private readonly IAdminEntryTypeService entryTypeService;
	private readonly IWorldService worldService;

	public EntryTypesController(IAdminEntryTypeService entryTypeService, IWorldService worldService)
	{
		this.entryTypeService = entryTypeService;
		this.worldService = worldService;
	}

	[HttpGet]
	public async Task<IActionResult> Index()
	{
		return View(await entryTypeService.GetAllAsync());
	}

	[HttpGet]
	public async Task<IActionResult> Create()
	{
		var model = new AdminEntryTypeFormViewModel();
		await PopulateWorldsAsync(model);
		return View(model);
	}

	[HttpPost]
	public async Task<IActionResult> Create(AdminEntryTypeFormViewModel model)
	{
		await PopulateWorldsAsync(model);
		if (!model.Worlds.Any(world => world.Id == model.WorldId))
		{
			ModelState.AddModelError(nameof(model.WorldId), "Please select a world you own.");
		}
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
		var model = await entryTypeService.GetForEditAsync(id);
		await PopulateWorldsAsync(model);
		return View(model);
	}

	[HttpPost]
	public async Task<IActionResult> Edit(int id, AdminEntryTypeFormViewModel model)
	{
		var existing = await entryTypeService.GetForEditAsync(id);
		model.Id = id;
		model.WorldId = existing.WorldId;
		ModelState.Remove(nameof(model.WorldId));
		await PopulateWorldsAsync(model);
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

	private async Task PopulateWorldsAsync(AdminEntryTypeFormViewModel model) =>
		model.Worlds = (await worldService.GetMineAsync()).Where(world => world.Role == WorldRole.Owner).ToList();

	[HttpGet]
	public async Task<IActionResult> Delete(int id)
	{
		return View(await entryTypeService.GetForDeleteAsync(id));
	}

	[HttpPost]
	public async Task<IActionResult> DeleteConfirmed(int id) =>
		RedirectWithResult(await entryTypeService.DeleteAsync(id), "The entry type was deleted.");
}