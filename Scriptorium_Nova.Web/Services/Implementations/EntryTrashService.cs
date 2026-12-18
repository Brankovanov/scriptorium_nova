using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class EntryTrashService : IEntryTrashService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService access;

    public EntryTrashService(ApplicationDbContext context, ICurrentUserService currentUser, IWorldAccessService access)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.access = access;
    }

    public async Task<IReadOnlyList<TrashedEntryViewModel>> GetAsync(int worldId)
    {
        await access.RequireRoleAsync(worldId, WorldRole.Author);
        string userId = currentUser.GetRequiredUserId();
        return await context.Entries.IgnoreQueryFilters().AsNoTracking()
            .Where(entry => entry.WorldId == worldId && entry.DeletedOn != null && entry.World.DeletedOn == null &&
                context.WorldMembers.Any(member => member.WorldId == worldId && member.UserId == userId && member.Role >= WorldRole.Author))
            .OrderByDescending(entry => entry.DeletedOn).ThenByDescending(entry => entry.Id)
            .Select(entry => new TrashedEntryViewModel(entry.Id, entry.Name, entry.EntryType.Name, entry.DeletedOn!.Value))
            .ToListAsync();
    }

    public async Task<bool> RestoreAsync(int worldId, int entryId)
    {
        await access.RequireRoleAsync(worldId, WorldRole.Author);
        string userId = currentUser.GetRequiredUserId();
        Entry? entry = await context.Entries.IgnoreQueryFilters().FirstOrDefaultAsync(candidate =>
            candidate.Id == entryId && candidate.WorldId == worldId && candidate.DeletedOn != null && candidate.World.DeletedOn == null &&
            context.WorldMembers.Any(member => member.WorldId == worldId && member.UserId == userId && member.Role >= WorldRole.Author));
        if (entry == null) return false;
        entry.DeletedOn = null;
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = worldId,
            ActorId = userId,
            Action = "entry.restored",
            Detail = $"Entry ID: {entryId}"
        });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new EntryConcurrencyException();
        }
        return true;
    }
}
