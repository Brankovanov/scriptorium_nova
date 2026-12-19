using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Publishing;

namespace Scriptorium_Nova.Web.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/public")]
[EnableRateLimiting("public-read")]
public sealed class PublicApiController : ControllerBase, IActionFilter
{
    private readonly IPublishingService publishing;

    public PublicApiController(IPublishingService publishing)
    {
        this.publishing = publishing;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl = "no-store";
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }

    [HttpGet("worlds")]
    [ProducesResponseType(typeof(IReadOnlyList<PublicWorldSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Worlds()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await publishing.GetGalleryAsync());
    }

    [HttpGet("worlds/{slug}")]
    [ProducesResponseType(typeof(PublicWorldDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> World(string slug, [FromQuery] string? token)
    {
        PublicWorldDetailsDto? result = await publishing.GetWorldAsync(slug, token);
        if (result == null)
        {
            return NotFound();
        }

        SetCacheHeaders(result.Visibility);
        await ApplyCorsAsync(slug, token);
        return Ok(result);
    }

    [HttpGet("worlds/{slug}/entries")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Entries(string slug, [FromQuery] string? token, [FromQuery] PublicEntryQuery query)
    {
        PagedResult<PublicEntrySummaryDto>? result = await publishing.GetEntriesAsync(slug, token, query);
        if (result == null)
        {
            return NotFound();
        }

        await SetWorldResponseAsync(slug, token);
        await ApplyCorsAsync(slug, token);
        return Ok(result);
    }

    [HttpGet("worlds/{slug}/entries/{entryId:int}")]
    [ProducesResponseType(typeof(PublicEntryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Entry(string slug, int entryId, [FromQuery] string? token)
    {
        PublicEntryDto? result = await publishing.GetEntryAsync(slug, token, entryId);
        if (result == null)
        {
            return NotFound();
        }

        await SetWorldResponseAsync(slug, token);
        await ApplyCorsAsync(slug, token);
        return Ok(result);
    }

    [HttpGet("worlds/{slug}/tags")]
    [ProducesResponseType(typeof(IReadOnlyList<PublicTagDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Tags(string slug, [FromQuery] string? token)
    {
        IReadOnlyList<PublicTagDto>? result = await publishing.GetTagsAsync(slug, token);
        if (result == null)
        {
            return NotFound();
        }

        await SetWorldResponseAsync(slug, token);
        await ApplyCorsAsync(slug, token);
        return Ok(result);
    }

    [HttpGet("worlds/{slug}/relationships")]
    [ProducesResponseType(typeof(IReadOnlyList<PublicRelationshipDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Relationships(string slug, [FromQuery] string? token)
    {
        IReadOnlyList<PublicRelationshipDto>? result = await publishing.GetRelationshipsAsync(slug, token);
        if (result == null)
        {
            return NotFound();
        }

        await SetWorldResponseAsync(slug, token);
        await ApplyCorsAsync(slug, token);
        return Ok(result);
    }

    [HttpOptions("worlds/{slug}/{**path}")]
    public async Task<IActionResult> Options(string slug, [FromQuery] string? token)
    {
        string? origin = Request.Headers.Origin;
        if (origin != null && await publishing.IsOriginAllowedAsync(slug, token, origin))
        {
            AddCorsHeaders(origin);
        }

        return NoContent();
    }

    private async Task SetWorldResponseAsync(string slug, string? token)
    {
        PublicWorldDetailsDto? world = await publishing.GetWorldAsync(slug, token);
        if (world != null)
        {
            SetCacheHeaders(world.Visibility);
        }
    }

    private async Task ApplyCorsAsync(string slug, string? token)
    {
        string? origin = Request.Headers.Origin;
        if (origin != null && await publishing.IsOriginAllowedAsync(slug, token, origin))
        {
            AddCorsHeaders(origin);
        }
    }

    private void AddCorsHeaders(string origin)
    {
        Response.Headers.AccessControlAllowOrigin = origin;
        Response.Headers.AccessControlAllowMethods = "GET, OPTIONS";
        Response.Headers.AccessControlAllowHeaders = "Accept, Content-Type";
        Response.Headers.AppendCommaSeparatedValues("Vary", "Origin");
    }

    private void SetCacheHeaders(WorldVisibility visibility)
    {
        Response.Headers.CacheControl = "no-store";
        if (visibility == WorldVisibility.Unlisted)
        {
            Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        }
    }
}
