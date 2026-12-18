using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class WorldEntryTypeService : IWorldEntryTypeService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;

    public WorldEntryTypeService(ApplicationDbContext context, ICurrentUserService currentUser, IWorldAccessService worldAccess)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
    }

    public async Task<WorldEntryTypeIndexViewModel> GetAllAsync(int worldId)
    {
        World world = await RequireOwnerAsync(worldId);
        return new WorldEntryTypeIndexViewModel
        {
            WorldId = world.Id,
            WorldName = world.Name,
            EntryTypes = await context.EntryTypes.AsNoTracking()
                .Where(type => type.WorldId == worldId)
                .OrderBy(type => type.Name)
                .Select(type => new EntryTypeListItemViewModel
                {
                    Id = type.Id,
                    Name = type.Name,
                    Description = type.Description,
                    WorldId = worldId,
                    WorldName = world.Name,
                    EntriesCount = type.Entries.Count
                }).ToListAsync()
        };
    }

    public async Task<EntryTypeFormViewModel> GetForCreateAsync(int worldId)
    {
        World world = await RequireOwnerAsync(worldId);
        return new EntryTypeFormViewModel { WorldId = world.Id, WorldName = world.Name };
    }

    public async Task<EntryTypeFormViewModel> GetForEditAsync(int worldId, int id)
    {
        World world = await RequireOwnerAsync(worldId);
        EntryType type = await RequireTypeAsync(worldId, id);
        return new EntryTypeFormViewModel
        {
            Id = type.Id,
            WorldId = world.Id,
            WorldName = world.Name,
            Name = type.Name,
            Description = type.Description
        };
    }

    public async Task<ServiceResult> CreateAsync(int worldId, EntryTypeFormViewModel model)
    {
        await RequireOwnerAsync(worldId);
        string name = model.Name.Trim();
        if (await NameTakenAsync(worldId, name))
        {
            return ServiceResult.Failure($"An entry type named '{name}' already exists in this world.");
        }

        context.EntryTypes.Add(new EntryType
        {
            WorldId = worldId,
            Name = name,
            Description = NormalizeOptional(model.Description)
        });
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> EditAsync(int worldId, int id, EntryTypeFormViewModel model)
    {
        await RequireOwnerAsync(worldId);
        EntryType type = await RequireTypeAsync(worldId, id);
        string name = model.Name.Trim();
        if (await NameTakenAsync(worldId, name, id))
        {
            return ServiceResult.Failure($"An entry type named '{name}' already exists in this world.");
        }

        type.Name = name;
        type.Description = NormalizeOptional(model.Description);
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<EntryTypeDeleteViewModel> GetForDeleteAsync(int worldId, int id)
    {
        World world = await RequireOwnerAsync(worldId);
        EntryType type = await RequireTypeAsync(worldId, id);
        return new EntryTypeDeleteViewModel
        {
            Id = type.Id,
            Name = type.Name,
            WorldId = world.Id,
            WorldName = world.Name,
            EntriesCount = await context.Entries.IgnoreQueryFilters().CountAsync(entry => entry.EntryTypeId == id),
            RelationshipTypesCount = await context.RelationshipTypeSourceEntryTypes.CountAsync(allowed =>
                allowed.WorldId == worldId && allowed.EntryTypeId == id) +
                await context.RelationshipTypeTargetEntryTypes.CountAsync(allowed =>
                    allowed.WorldId == worldId && allowed.EntryTypeId == id)
        };
    }

    public async Task<ServiceResult> DeleteAsync(int worldId, int id)
    {
        await RequireOwnerAsync(worldId);
        EntryType type = await RequireTypeAsync(worldId, id);
        int entryUsage = await context.Entries.IgnoreQueryFilters().CountAsync(entry => entry.EntryTypeId == id);
        int relationshipTypeUsage = await context.RelationshipTypeSourceEntryTypes.CountAsync(allowed =>
            allowed.WorldId == worldId && allowed.EntryTypeId == id) +
            await context.RelationshipTypeTargetEntryTypes.CountAsync(allowed =>
                allowed.WorldId == worldId && allowed.EntryTypeId == id);
        if (entryUsage > 0 || relationshipTypeUsage > 0)
        {
            string message = entryUsage > 0
                ? $"'{type.Name}' is used by {entryUsage} entr{(entryUsage == 1 ? "y" : "ies")}, including entries in trash. Reassign active entries, and restore and reassign trashed entries before deleting this type."
                : $"'{type.Name}' is allowed by {relationshipTypeUsage} relationship type{(relationshipTypeUsage == 1 ? string.Empty : "s")}. Update those relationship types before deleting this type.";
            return ServiceResult.Failure(message);
        }

        context.EntryTypes.Remove(type);
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = worldId,
            ActorId = currentUser.GetRequiredUserId(),
            Action = "entry_type.deleted",
            Detail = $"Entry type ID: {id}"
        });
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    private async Task<World> RequireOwnerAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
        World world = await context.Worlds.AsNoTracking().SingleAsync(world => world.Id == worldId);
        if (world.OwnerId != currentUser.GetRequiredUserId())
        {
            throw new ForbiddenException("Only the world owner can manage its entry types.");
        }
        return world;
    }

    private async Task<EntryType> RequireTypeAsync(int worldId, int id) =>
        await context.EntryTypes.SingleOrDefaultAsync(type => type.WorldId == worldId && type.Id == id)
        ?? throw new NotFoundException($"Entry type {id} was not found in this world.");

    private Task<bool> NameTakenAsync(int worldId, string name, int? excludedId = null)
    {
        string normalized = UniqueNameNormalizer.Normalize(name);
        return context.EntryTypes.AnyAsync(type => type.WorldId == worldId &&
            type.NameNormalized == normalized && (excludedId == null || type.Id != excludedId));
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
