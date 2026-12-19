using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Publishing;

namespace Scriptorium_Nova.Web.Controllers;

[Area("Public")]
[AllowAnonymous]
[Route("public")]
[EnableRateLimiting("public-read")]
public sealed class PublicWorldsController : Controller
{
    private readonly IPublishingService publishing;

    public PublicWorldsController(IPublishingService publishing)
    {
        this.publishing = publishing;
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl = "no-store";
        base.OnActionExecuting(context);
    }

    [HttpGet("")]
    [HttpGet("worlds")]
    public async Task<IActionResult> Index()
    {
        Response.Headers.CacheControl = "no-store";
        return View(new PublicGalleryViewModel { Worlds = await publishing.GetGalleryAsync() });
    }

    [HttpGet("worlds/{slug}")]
    public async Task<IActionResult> Details(string slug, [FromQuery] string? token, [FromQuery] PublicEntryQuery query)
    {
        PublicWorldDetailsDto? world = await publishing.GetWorldAsync(slug, token);
        if (world == null)
        {
            return NotFound();
        }

        PagedResult<PublicEntrySummaryDto>? entries = await publishing.GetEntriesAsync(slug, token, query);
        if (entries == null)
        {
            return NotFound();
        }

        SetCacheHeaders(world.Visibility);
        return View(new PublicWorldPageViewModel
        {
            World = world,
            Entries = entries,
            Query = query,
            ShareToken = token
        });
    }

    [HttpGet("worlds/{slug}/entries/{entryId:int}/media/{mediaId:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Media(string slug, int entryId, int mediaId, [FromQuery] string? token, [FromQuery] bool thumbnail = false)
    {
        PublicEntryMediaFileDto? file = await publishing.GetMediaAsync(slug, token, entryId, mediaId, thumbnail);
        if (file == null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        return File(file.Bytes, file.ContentType);
    }

    [HttpGet("worlds/{slug}/entries/{entryId:int}")]
    public async Task<IActionResult> Entry(string slug, int entryId, [FromQuery] string? token)
    {
        PublicWorldDetailsDto? world = await publishing.GetWorldAsync(slug, token);
        PublicEntryDto? entry = await publishing.GetEntryAsync(slug, token, entryId);
        if (world == null || entry == null)
        {
            return NotFound();
        }

        SetCacheHeaders(world.Visibility);
        return View("Entry", new PublicEntryPageViewModel
        {
            Slug = slug,
            WorldName = world.Name,
            ShareToken = token,
            Entry = entry
        });
    }

    private void SetCacheHeaders(WorldVisibility visibility)
    {
        Response.Headers.CacheControl = "no-store";
        if (visibility == WorldVisibility.Unlisted)
        {
            Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            ViewData["NoIndex"] = true;
            return;
        }

        ViewData["NoIndex"] = false;
    }
}
