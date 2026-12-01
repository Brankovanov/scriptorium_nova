using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

public class WorldsController : AdminController
{
    private readonly IAdminWorldService worldService;

    public WorldsController(IAdminWorldService worldService)
    {
        this.worldService = worldService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await worldService.GetAllAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        return View(await worldService.GetForDeleteAsync(id));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteConfirmed(int id) =>
        RedirectWithResult(await worldService.DeleteAsync(id), "The world was deleted.");
}