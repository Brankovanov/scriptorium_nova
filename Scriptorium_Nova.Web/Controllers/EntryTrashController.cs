using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/Trash")]
public sealed class EntryTrashController : Controller
{
    private readonly IEntryTrashService trash;
    public EntryTrashController(IEntryTrashService trash) => this.trash = trash;

    [HttpGet]
    public async Task<IActionResult> Index([FromRoute] int worldId)
    {
        ViewData["WorldId"] = worldId;
        return View(await trash.GetAsync(worldId));
    }

    [HttpPost("{entryId:int}/Restore")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore([FromRoute] int worldId, [FromRoute] int entryId)
    {
        if (!await trash.RestoreAsync(worldId, entryId)) return NotFound();
        return RedirectToAction("Details", "Entries", new { id = entryId });
    }
}
