using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/Tags")]
public class WorldTagsController : Controller
{
    private readonly IWorldTagService tags;

    public WorldTagsController(IWorldTagService tags)
    {
        this.tags = tags;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromRoute] int worldId) => View(await tags.GetAllAsync(worldId));
}
