using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

public sealed class ActivityController : AdminController
{
    private readonly IActivityLogService activity;
    public ActivityController(IActivityLogService activity) => this.activity = activity;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await activity.GetGlobalAsync());
}
