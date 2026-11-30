using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class WorldAccessService : IWorldAccessService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;

    public WorldAccessService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task<WorldRole> RequireRoleAsync(int worldId, WorldRole minimum)
    {
        string userId = currentUser.GetRequiredUserId();

        WorldRole? role = await context.WorldMembers
            .AsNoTracking()
            .Where(m => m.WorldId == worldId && m.UserId == userId)
            .Select(m => (WorldRole?)m.Role)
            .FirstOrDefaultAsync();

        if (role == null)
        {
            // Same answer for "no such world" and "not your world".
            throw new NotFoundException($"World {worldId} was not found.");
        }

        if (role < minimum)
        {
            throw new ForbiddenException($"This action requires the {minimum} role.");
        }

        return role.Value;
    }
}