using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("worlds/{worldId:int}/structure")]
public sealed class WorldStructureController : Controller
{
    private readonly IWorldStructureService structure;
    private readonly ApplicationDbContext context;

    public WorldStructureController(IWorldStructureService structure, ApplicationDbContext context)
    {
        this.structure = structure;
        this.context = context;
    }

    [HttpGet("graph.json")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Graph([FromRoute] int worldId, [FromQuery] int? entryId)
    {
        return Ok(await structure.GetGraphAsync(worldId, entryId));
    }

    [HttpGet("consistency")]
    public async Task<IActionResult> Consistency([FromRoute] int worldId)
    {
        return View(await structure.GetConsistencyReportAsync(worldId));
    }

    [HttpGet("timeline")]
    public async Task<IActionResult> Timeline([FromRoute] int worldId)
    {
        var entries = await context.Entries.AsNoTracking()
            .Where(entry => entry.WorldId == worldId &&
                (entry.TimelineEra.HasValue || entry.TimelineYear.HasValue || entry.TimelineMonth.HasValue || entry.TimelineDay.HasValue))
            .OrderBy(entry => entry.TimelineEra)
            .ThenBy(entry => entry.TimelineYear)
            .ThenBy(entry => entry.TimelineMonth)
            .ThenBy(entry => entry.TimelineDay)
            .ThenBy(entry => entry.Name)
            .Select(entry => new
            {
                entry.Id,
                entry.Name,
                entry.TimelineEra,
                entry.TimelineYear,
                entry.TimelineMonth,
                entry.TimelineDay
            })
            .ToListAsync();
        return View(new WorldTimelineViewModel
        {
            WorldId = worldId,
            Entries = entries.Select(entry => new WorldTimelineEntryViewModel
            {
                Id = entry.Id,
                Name = entry.Name,
                Era = entry.TimelineEra,
                Year = entry.TimelineYear,
                Month = entry.TimelineMonth,
                Day = entry.TimelineDay
            }).ToList()
        });
    }
}
