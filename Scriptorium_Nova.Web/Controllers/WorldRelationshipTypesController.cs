using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/RelationshipTypes")]
public class WorldRelationshipTypesController : Controller
{
    private readonly IWorldRelationshipTypeService relationshipTypes;

    public WorldRelationshipTypesController(IWorldRelationshipTypeService relationshipTypes)
    {
        this.relationshipTypes = relationshipTypes;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromRoute] int worldId) =>
        View(await relationshipTypes.GetAllAsync(worldId));

    [HttpGet("Create")]
    public async Task<IActionResult> Create([FromRoute] int worldId) =>
        View(await relationshipTypes.GetForCreateAsync(worldId));

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromRoute] int worldId, RelationshipTypeFormViewModel model)
    {
        RelationshipTypeFormViewModel formContext = await relationshipTypes.GetForCreateAsync(worldId);
        SetWorldContext(model, formContext, 0);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await relationshipTypes.CreateAsync(worldId, model);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.Name), result.Error!);
            return View(model);
        }

        TempData["Success"] = $"Relationship type '{model.Name.Trim()}' was created.";
        return RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpGet("{id:int}/Edit")]
    public async Task<IActionResult> Edit([FromRoute] int worldId, [FromRoute] int id) =>
        View(await relationshipTypes.GetForEditAsync(worldId, id));

    [HttpPost("{id:int}/Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        [FromRoute] int worldId,
        [FromRoute] int id,
        RelationshipTypeFormViewModel model)
    {
        RelationshipTypeFormViewModel formContext = await relationshipTypes.GetForEditAsync(worldId, id);
        SetWorldContext(model, formContext, id);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await relationshipTypes.EditAsync(worldId, id, model);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.Name), result.Error!);
            return View(model);
        }

        TempData["Success"] = $"Relationship type '{model.Name.Trim()}' was saved.";
        return RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpGet("{id:int}/Delete")]
    public async Task<IActionResult> Delete([FromRoute] int worldId, [FromRoute] int id) =>
        View(await relationshipTypes.GetForDeleteAsync(worldId, id));

    [HttpPost("{id:int}/Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int worldId, [FromRoute] int id)
    {
        ServiceResult result = await relationshipTypes.DeleteAsync(worldId, id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "The relationship type was deleted."
            : result.Error;
        return RedirectToAction(nameof(Index), new { worldId });
    }

    private void SetWorldContext(
        RelationshipTypeFormViewModel model,
        RelationshipTypeFormViewModel formContext,
        int id)
    {
        model.Id = id;
        model.WorldId = formContext.WorldId;
        model.WorldName = formContext.WorldName;
        model.EntryTypes = formContext.EntryTypes;
        ModelState.Remove(nameof(model.Id));
        ModelState.Remove(nameof(model.WorldId));
        ModelState.Remove(nameof(model.WorldName));
        ModelState.Remove(nameof(model.EntryTypes));
    }
}
