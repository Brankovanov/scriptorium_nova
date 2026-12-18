using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("worlds/trash")]
public sealed class WorldTrashController : Controller
{
    private readonly IWorldTrashService trash;
    public WorldTrashController(IWorldTrashService trash) => this.trash = trash;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await trash.GetMineAsync());

    [HttpPost("{id:int}/restore")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore([FromRoute] int id)
    {
        if (!await trash.RestoreAsync(id)) return NotFound();
        return RedirectToAction("Details", "Worlds", new { id });
    }
}
