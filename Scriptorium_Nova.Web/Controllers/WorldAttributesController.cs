using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/EntryTypes/{entryTypeId:int}/Attributes")]
public sealed class WorldAttributesController : Controller
{
    private readonly ApplicationDbContext context;
    private readonly ICustomAttributeService attributes;
    private readonly IWorldAccessService worldAccess;

    public WorldAttributesController(
        ApplicationDbContext context,
        ICustomAttributeService attributes,
        IWorldAccessService worldAccess)
    {
        this.context = context;
        this.attributes = attributes;
        this.worldAccess = worldAccess;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int worldId, int entryTypeId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
        var type = await context.EntryTypes.AsNoTracking()
            .Include(candidate => candidate.World)
            .SingleOrDefaultAsync(candidate => candidate.Id == entryTypeId && candidate.WorldId == worldId)
            ?? throw new NotFoundException("Entry type was not found in this world.");
        ViewData["WorldId"] = worldId;
        ViewData["EntryTypeId"] = entryTypeId;
        ViewData["Title"] = $"Attributes for {type.Name}";
        return View(await attributes.GetDefinitionsAsync(entryTypeId));
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create(int worldId, int entryTypeId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
        var type = await context.EntryTypes.AsNoTracking()
            .Include(candidate => candidate.World)
            .SingleOrDefaultAsync(candidate => candidate.Id == entryTypeId && candidate.WorldId == worldId)
            ?? throw new NotFoundException("Entry type was not found in this world.");
        return View(new AttributeDefinitionFormViewModel
        {
            WorldId = worldId,
            EntryTypeId = entryTypeId,
            WorldName = type.World.Name,
            EntryTypeName = type.Name
        });
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int worldId, int entryTypeId, AttributeDefinitionFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await attributes.CreateDefinitionAsync(worldId, entryTypeId, model.Name,
            model.DataType, model.Required, model.Order, model.Choices);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.Name), result.Error!);
            return View(model);
        }

        TempData["Success"] = "The custom attribute was created.";
        return RedirectToAction(nameof(Index), new { worldId, entryTypeId });
    }

    [HttpPost("{definitionId:int}/Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int worldId, int entryTypeId, int definitionId)
    {
        ServiceResult result = await attributes.DeleteDefinitionAsync(worldId, entryTypeId, definitionId);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "The custom attribute was deleted."
            : result.Error;
        return RedirectToAction(nameof(Index), new { worldId, entryTypeId });
    }
}
