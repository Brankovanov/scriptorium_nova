using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("world-context")]
public class WorldContextController : Controller
{
    private readonly IActiveWorldService activeWorld;

    public WorldContextController(IActiveWorldService activeWorld)
    {
        this.activeWorld = activeWorld;
    }

    [HttpPost("active-world")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActiveWorld([FromForm] int? worldId)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        await activeWorld.SetActiveWorldAsync(worldId);
        return worldId.HasValue
            ? RedirectToAction("Index", "Entries", new { worldId })
            : RedirectToAction("Index", "Entries", new { allWorlds = true });
    }
}
