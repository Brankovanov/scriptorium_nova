using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("worlds")]
public class WorldsController : Controller
{
    private readonly IWorldService worldService;

    public WorldsController(IWorldService worldService)
    {
        this.worldService = worldService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        return View(await worldService.GetMineAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        return View(await worldService.GetDetailsAsync(id));
    }

    [HttpGet("create")]
    public IActionResult Create()
    {
        return View(new WorldFormViewModel());
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(WorldFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        int id = await worldService.CreateAsync(model);

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id)
    {
        return View(await worldService.GetForEditAsync(id));
    }

    [HttpPost("{id:int}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, WorldFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            WorldFormViewModel current = await worldService.GetForEditAsync(id);
            model.Slug = current.Slug;
            model.ShareToken = current.ShareToken;
            return View(model);
        }

        await worldService.EditAsync(id, model);

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("{id:int}/delete")]
    public async Task<IActionResult> Delete(int id)
    {
        return View(await worldService.GetForDeleteAsync(id));
    }

    [HttpPost("{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        await worldService.DeleteAsync(id);

        return RedirectToAction(nameof(Index));
    }
}