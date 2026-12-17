using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Tags;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class WorldTagService : IWorldTagService
{
    private readonly ApplicationDbContext context;
    private readonly IWorldAccessService worldAccess;

    public WorldTagService(ApplicationDbContext context, IWorldAccessService worldAccess)
    {
        this.context = context;
        this.worldAccess = worldAccess;
    }

    public async Task<WorldTagIndexViewModel> GetAllAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);

        return await context.Worlds
            .AsNoTracking()
            .Where(world => world.Id == worldId)
            .Select(world => new WorldTagIndexViewModel
            {
                WorldId = world.Id,
                WorldName = world.Name,
                Tags = world.Tags
                    .Where(tag => tag.EntryTags.Any())
                    .OrderBy(tag => tag.Name)
                    .Select(tag => new WorldTagListItemViewModel
                    {
                        Name = tag.Name,
                        EntryCount = tag.EntryTags.Count
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException($"World {worldId} was not found.");
    }
}
