using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/Activity")]
public sealed class WorldActivityController : Controller
{
    private readonly IActivityLogService activity;
    public WorldActivityController(IActivityLogService activity) => this.activity = activity;

    [HttpGet]
    public async Task<IActionResult> Index([FromRoute] int worldId)
    {
        ViewData["WorldId"] = worldId;
        return View(await activity.GetWorldAsync(worldId));
    }
}
