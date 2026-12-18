using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("notifications")]
public sealed class NotificationsController : Controller
{
    private readonly INotificationService notifications;
    public NotificationsController(INotificationService notifications) => this.notifications = notifications;

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await notifications.GetMineAsync());

    [HttpPost("{id:long}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(long id)
    {
        if (!await notifications.MarkReadAsync(id)) return NotFound();
        return RedirectToAction(nameof(Index));
    }
}
