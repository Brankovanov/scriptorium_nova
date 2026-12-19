using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("worlds/{worldId:int}/entries/{entryId:int}/media")]
public sealed class EntryMediaController : Controller
{
    private readonly IEntryMediaService media;

    public EntryMediaController(IEntryMediaService media)
    {
        this.media = media;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(int worldId, int entryId, IFormFile file)
    {
        await media.UploadAsync(worldId, entryId, file);
        return RedirectToAction("Details", "Entries", new { id = entryId });
    }

    [HttpPost("{mediaId:int}/cover")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCover(int worldId, int entryId, int mediaId)
    {
        if (!await media.SetCoverAsync(worldId, entryId, mediaId))
        {
            return NotFound();
        }

        return RedirectToAction("Details", "Entries", new { id = entryId });
    }

    [HttpPost("{mediaId:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int worldId, int entryId, int mediaId)
    {
        if (!await media.DeleteAsync(worldId, entryId, mediaId))
        {
            return NotFound();
        }

        return RedirectToAction("Details", "Entries", new { id = entryId });
    }

    [HttpGet("{mediaId:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> File(int worldId, int entryId, int mediaId)
    {
        return await ReturnFileAsync(worldId, entryId, mediaId, false);
    }

    [HttpGet("{mediaId:int}/thumbnail")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Thumbnail(int worldId, int entryId, int mediaId)
    {
        return await ReturnFileAsync(worldId, entryId, mediaId, true);
    }

    private async Task<IActionResult> ReturnFileAsync(int worldId, int entryId, int mediaId, bool thumbnail)
    {
        var file = await media.GetFileAsync(worldId, entryId, mediaId, thumbnail);
        return file == null
            ? NotFound()
            : File(file.Bytes, file.ContentType);
    }
}
