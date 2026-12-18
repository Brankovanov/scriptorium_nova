using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class WorldTrashService : IWorldTrashService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;

    public WorldTrashService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task<IReadOnlyList<TrashedWorldViewModel>> GetMineAsync()
    {
        string userId = currentUser.GetRequiredUserId();
        return await context.Worlds.IgnoreQueryFilters().AsNoTracking()
            .Where(world => world.DeletedOn != null && world.OwnerId == userId &&
                context.WorldMembers.IgnoreQueryFilters().Any(member => member.WorldId == world.Id && member.UserId == userId && member.Role == WorldRole.Owner))
            .OrderByDescending(world => world.DeletedOn).ThenByDescending(world => world.Id)
            .Select(world => new TrashedWorldViewModel(world.Id, world.Name, world.DeletedOn!.Value))
            .ToListAsync();
    }

    public async Task<bool> RestoreAsync(int worldId)
    {
        string userId = currentUser.GetRequiredUserId();
        World? world = await context.Worlds.IgnoreQueryFilters().SingleOrDefaultAsync(item => item.Id == worldId &&
            item.DeletedOn != null && item.OwnerId == userId &&
            context.WorldMembers.IgnoreQueryFilters().Any(member => member.WorldId == item.Id && member.UserId == userId && member.Role == WorldRole.Owner));
        if (world == null) return false;
        world.DeletedOn = null;
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = worldId,
            ActorId = userId,
            Action = "world.restored"
        });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new WorldConcurrencyException();
        }
        return true;
    }
}
