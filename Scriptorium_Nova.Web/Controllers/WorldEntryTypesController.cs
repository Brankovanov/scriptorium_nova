using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/EntryTypes")]
public class WorldEntryTypesController : Controller
{
    private readonly IWorldEntryTypeService entryTypes;

    public WorldEntryTypesController(IWorldEntryTypeService entryTypes)
    {
        this.entryTypes = entryTypes;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromRoute] int worldId) => View(await entryTypes.GetAllAsync(worldId));

    [HttpGet("Create")]
    public async Task<IActionResult> Create([FromRoute] int worldId) => View(await entryTypes.GetForCreateAsync(worldId));

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromRoute] int worldId, EntryTypeFormViewModel model)
    {
        EntryTypeFormViewModel context = await entryTypes.GetForCreateAsync(worldId);
        SetWorldContext(model, context, 0);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await entryTypes.CreateAsync(worldId, model);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.Name), result.Error!);
            return View(model);
        }

        TempData["Success"] = $"Entry type '{model.Name.Trim()}' was created.";
        return RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpGet("{id:int}/Edit")]
    public async Task<IActionResult> Edit([FromRoute] int worldId, [FromRoute] int id) =>
        View(await entryTypes.GetForEditAsync(worldId, id));

    [HttpPost("{id:int}/Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int worldId, [FromRoute] int id, EntryTypeFormViewModel model)
    {
        EntryTypeFormViewModel context = await entryTypes.GetForEditAsync(worldId, id);
        SetWorldContext(model, context, id);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await entryTypes.EditAsync(worldId, id, model);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.Name), result.Error!);
            return View(model);
        }

        TempData["Success"] = $"Entry type '{model.Name.Trim()}' was saved.";
        return RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpGet("{id:int}/Delete")]
    public async Task<IActionResult> Delete([FromRoute] int worldId, [FromRoute] int id) =>
        View(await entryTypes.GetForDeleteAsync(worldId, id));

    [HttpPost("{id:int}/Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int worldId, [FromRoute] int id)
    {
        ServiceResult result = await entryTypes.DeleteAsync(worldId, id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "The entry type was deleted."
            : result.Error;
        return RedirectToAction(nameof(Index), new { worldId });
    }

    private void SetWorldContext(EntryTypeFormViewModel model, EntryTypeFormViewModel context, int id)
    {
        model.Id = id;
        model.WorldId = context.WorldId;
        model.WorldName = context.WorldName;
        ModelState.Remove(nameof(model.Id));
        ModelState.Remove(nameof(model.WorldId));
        ModelState.Remove(nameof(model.WorldName));
    }
}
