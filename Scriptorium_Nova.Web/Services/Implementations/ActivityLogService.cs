using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class ActivityLogService : IActivityLogService
{
    private const int PageLimit = 200;
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService access;

    public ActivityLogService(ApplicationDbContext context, ICurrentUserService currentUser, IWorldAccessService access)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.access = access;
    }

    public async Task<IReadOnlyList<ActivityLogEntry>> GetWorldAsync(int worldId)
    {
        await access.RequireRoleAsync(worldId, WorldRole.Owner);
        string userId = currentUser.GetRequiredUserId();
        if (!await context.Worlds.AsNoTracking().AnyAsync(world => world.Id == worldId && world.OwnerId == userId))
            throw new ForbiddenException("Only the world owner can view its activity.");
        return await context.ActivityLogEntries.AsNoTracking().Where(entry => entry.WorldId == worldId &&
                context.Worlds.Any(world => world.Id == worldId && world.OwnerId == userId) &&
                context.WorldMembers.Any(member => member.WorldId == worldId && member.UserId == userId && member.Role == WorldRole.Owner))
            .OrderByDescending(entry => entry.Id).Take(PageLimit).ToListAsync();
    }

    public async Task<IReadOnlyList<ActivityLogEntry>> GetGlobalAsync()
    {
        if (!currentUser.IsInRole(RoleNames.Administrator))
            throw new ForbiddenException("This action requires the Administrator role.");
        return await context.ActivityLogEntries.AsNoTracking()
            .OrderByDescending(entry => entry.Id).Take(PageLimit).ToListAsync();
    }
}
