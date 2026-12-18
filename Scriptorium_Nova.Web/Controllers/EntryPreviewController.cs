using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("worlds/{worldId:int}/entries/preview")]
public class EntryPreviewController : Controller
{
    private readonly IContentPreviewService contentPreviewService;

    public EntryPreviewController(IContentPreviewService contentPreviewService)
    {
        this.contentPreviewService = contentPreviewService;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview(
        [FromRoute] int worldId,
        [FromForm] EntryPreviewRequestViewModel request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        string html = await contentPreviewService.RenderPreviewAsync(worldId, request.Details);
        return Content(html, "text/html; charset=utf-8");
    }
}
