using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class WorldRelationshipTypeService : IWorldRelationshipTypeService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;

    public WorldRelationshipTypeService(
        ApplicationDbContext context,
        ICurrentUserService currentUser,
        IWorldAccessService worldAccess)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
    }

    public async Task<WorldRelationshipTypeIndexViewModel> GetAllAsync(int worldId)
    {
        World world = await RequireOwnerAsync(worldId);
        List<RelationshipType> types = await context.RelationshipTypes
            .AsNoTracking()
            .Where(type => type.WorldId == worldId)
            .OrderBy(type => type.Name)
            .ToListAsync();
        int[] typeIds = types.Select(type => type.Id).ToArray();
        Dictionary<int, string[]> sourceNames = await GetAllowedTypeNamesAsync(
            context.RelationshipTypeSourceEntryTypes.Where(allowed => typeIds.Contains(allowed.RelationshipTypeId)));
        Dictionary<int, string[]> targetNames = await GetAllowedTypeNamesAsync(
            context.RelationshipTypeTargetEntryTypes.Where(allowed => typeIds.Contains(allowed.RelationshipTypeId)));
        Dictionary<int, int> relationshipCounts = await context.Relationships
            .Where(relationship => typeIds.Contains(relationship.RelationshipTypeId))
            .GroupBy(relationship => relationship.RelationshipTypeId)
            .Select(group => new { TypeId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.TypeId, item => item.Count);

        return new WorldRelationshipTypeIndexViewModel
        {
            WorldId = world.Id,
            WorldName = world.Name,
            RelationshipTypes = types.Select(type => new RelationshipTypeListItemViewModel
            {
                Id = type.Id,
                Name = type.Name,
                InverseName = type.InverseName,
                SourceEntryTypeNames = sourceNames.GetValueOrDefault(type.Id) ?? [],
                TargetEntryTypeNames = targetNames.GetValueOrDefault(type.Id) ?? [],
                RelationshipsCount = relationshipCounts.GetValueOrDefault(type.Id)
            }).ToList()
        };
    }

    public async Task<RelationshipTypeFormViewModel> GetForCreateAsync(int worldId)
    {
        World world = await RequireOwnerAsync(worldId);
        return await CreateFormAsync(world.Id, world.Name);
    }

    public async Task<RelationshipTypeFormViewModel> GetForEditAsync(int worldId, int id)
    {
        World world = await RequireOwnerAsync(worldId);
        RelationshipType type = await RequireTypeAsync(worldId, id);
        RelationshipTypeFormViewModel model = await CreateFormAsync(world.Id, world.Name);
        model.Id = type.Id;
        model.Name = type.Name;
        model.InverseName = type.InverseName;
        model.SourceEntryTypeIds = await context.RelationshipTypeSourceEntryTypes
            .Where(allowed => allowed.RelationshipTypeId == id && allowed.WorldId == worldId)
            .Select(allowed => allowed.EntryTypeId)
            .ToListAsync();
        model.TargetEntryTypeIds = await context.RelationshipTypeTargetEntryTypes
            .Where(allowed => allowed.RelationshipTypeId == id && allowed.WorldId == worldId)
            .Select(allowed => allowed.EntryTypeId)
            .ToListAsync();
        return model;
    }

    public async Task<ServiceResult> CreateAsync(int worldId, RelationshipTypeFormViewModel model)
    {
        await RequireOwnerAsync(worldId);
        string name = model.Name.Trim();
        if (await NameTakenAsync(worldId, name))
        {
            return ServiceResult.Failure($"A relationship type named '{name}' already exists in this world.");
        }

        int[] sourceTypeIds = await ValidateEntryTypeIdsAsync(worldId, model.SourceEntryTypeIds);
        int[] targetTypeIds = await ValidateEntryTypeIdsAsync(worldId, model.TargetEntryTypeIds);
        RelationshipType type = new()
        {
            WorldId = worldId,
            Name = name,
            InverseName = NormalizeOptional(model.InverseName)
        };
        foreach (int entryTypeId in sourceTypeIds)
        {
            type.SourceEntryTypes.Add(new RelationshipTypeSourceEntryType
            {
                EntryTypeId = entryTypeId,
                WorldId = worldId
            });
        }
        foreach (int entryTypeId in targetTypeIds)
        {
            type.TargetEntryTypes.Add(new RelationshipTypeTargetEntryType
            {
                EntryTypeId = entryTypeId,
                WorldId = worldId
            });
        }

        context.RelationshipTypes.Add(type);
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> EditAsync(int worldId, int id, RelationshipTypeFormViewModel model)
    {
        await RequireOwnerAsync(worldId);
        RelationshipType type = await RequireTypeAsync(worldId, id);
        string name = model.Name.Trim();
        if (await NameTakenAsync(worldId, name, id))
        {
            return ServiceResult.Failure($"A relationship type named '{name}' already exists in this world.");
        }

        int[] sourceTypeIds = await ValidateEntryTypeIdsAsync(worldId, model.SourceEntryTypeIds);
        int[] targetTypeIds = await ValidateEntryTypeIdsAsync(worldId, model.TargetEntryTypeIds);
        var existingRelationships = await context.Relationships.IgnoreQueryFilters()
            .Where(relationship => relationship.RelationshipTypeId == id && relationship.WorldId == worldId)
            .Select(relationship => new
            {
                SourceEntryTypeId = relationship.SourceEntry.EntryTypeId,
                TargetEntryTypeId = relationship.TargetEntry.EntryTypeId
            })
            .ToListAsync();
        if ((sourceTypeIds.Length > 0 && existingRelationships.Any(relationship =>
                !sourceTypeIds.Contains(relationship.SourceEntryTypeId))) ||
            (targetTypeIds.Length > 0 && existingRelationships.Any(relationship =>
                !targetTypeIds.Contains(relationship.TargetEntryTypeId))))
        {
            return ServiceResult.Failure(
                "Allowed entry types cannot be narrowed because existing relationships use types that would no longer be allowed.");
        }

        type.Name = name;
        type.InverseName = NormalizeOptional(model.InverseName);
        foreach (RelationshipTypeSourceEntryType allowed in type.SourceEntryTypes.ToList())
        {
            if (!sourceTypeIds.Contains(allowed.EntryTypeId))
            {
                type.SourceEntryTypes.Remove(allowed);
            }
        }
        foreach (int entryTypeId in sourceTypeIds.Where(id =>
            type.SourceEntryTypes.All(allowed => allowed.EntryTypeId != id)))
        {
            type.SourceEntryTypes.Add(new RelationshipTypeSourceEntryType
            {
                EntryTypeId = entryTypeId,
                WorldId = worldId
            });
        }
        foreach (RelationshipTypeTargetEntryType allowed in type.TargetEntryTypes.ToList())
        {
            if (!targetTypeIds.Contains(allowed.EntryTypeId))
            {
                type.TargetEntryTypes.Remove(allowed);
            }
        }
        foreach (int entryTypeId in targetTypeIds.Where(id =>
            type.TargetEntryTypes.All(allowed => allowed.EntryTypeId != id)))
        {
            type.TargetEntryTypes.Add(new RelationshipTypeTargetEntryType
            {
                EntryTypeId = entryTypeId,
                WorldId = worldId
            });
        }

        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<RelationshipTypeDeleteViewModel> GetForDeleteAsync(int worldId, int id)
    {
        World world = await RequireOwnerAsync(worldId);
        RelationshipType type = await RequireTypeAsync(worldId, id);
        return new RelationshipTypeDeleteViewModel
        {
            Id = type.Id,
            WorldId = world.Id,
            WorldName = world.Name,
            Name = type.Name,
            RelationshipsCount = await context.Relationships.IgnoreQueryFilters().CountAsync(relationship =>
                relationship.RelationshipTypeId == id && relationship.WorldId == worldId)
        };
    }

    public async Task<ServiceResult> DeleteAsync(int worldId, int id)
    {
        await RequireOwnerAsync(worldId);
        RelationshipType type = await RequireTypeAsync(worldId, id);
        int usage = await context.Relationships.IgnoreQueryFilters().CountAsync(relationship =>
            relationship.RelationshipTypeId == id && relationship.WorldId == worldId);
        if (usage > 0)
        {
            return ServiceResult.Failure(
                $"'{type.Name}' is used by {usage} relationship{(usage == 1 ? string.Empty : "s")}. Remove those relationships before deleting this type.");
        }

        context.RelationshipTypes.Remove(type);
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = worldId,
            ActorId = currentUser.GetRequiredUserId(),
            Action = "relationship_type.deleted",
            Detail = $"Relationship type ID: {id}"
        });
        await context.SaveChangesAsync();
        return ServiceResult.Success();
    }

    private async Task<World> RequireOwnerAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
        World world = await context.Worlds.AsNoTracking().SingleAsync(candidate => candidate.Id == worldId);
        if (world.OwnerId != currentUser.GetRequiredUserId())
        {
            throw new ForbiddenException("Only the world owner can manage its relationship types.");
        }
        return world;
    }

    private async Task<RelationshipType> RequireTypeAsync(int worldId, int id) =>
        await context.RelationshipTypes
            .Include(type => type.SourceEntryTypes)
            .Include(type => type.TargetEntryTypes)
            .SingleOrDefaultAsync(type => type.WorldId == worldId && type.Id == id)
        ?? throw new NotFoundException($"Relationship type {id} was not found in this world.");

    private Task<bool> NameTakenAsync(int worldId, string name, int? excludedId = null)
    {
        string normalized = UniqueNameNormalizer.Normalize(name);
        return context.RelationshipTypes.AnyAsync(type => type.WorldId == worldId &&
            type.NameNormalized == normalized && (excludedId == null || type.Id != excludedId));
    }

    private async Task<RelationshipTypeFormViewModel> CreateFormAsync(int worldId, string worldName) => new()
    {
        WorldId = worldId,
        WorldName = worldName,
        EntryTypes = await context.EntryTypes.AsNoTracking()
            .Where(type => type.WorldId == worldId)
            .OrderBy(type => type.Name)
            .Select(type => new RelationshipEntryTypeOptionViewModel { Id = type.Id, Name = type.Name })
            .ToListAsync()
    };

    private async Task<int[]> ValidateEntryTypeIdsAsync(int worldId, IEnumerable<int> postedIds)
    {
        int[] ids = postedIds.Distinct().ToArray();
        int validCount = await context.EntryTypes.CountAsync(type => type.WorldId == worldId && ids.Contains(type.Id));
        if (validCount != ids.Length)
        {
            throw new NotFoundException("One or more allowed entry types were not found in this world.");
        }
        return ids;
    }

    private async Task<Dictionary<int, string[]>> GetAllowedTypeNamesAsync(
        IQueryable<RelationshipTypeSourceEntryType> allowedTypes)
    {
        var rows = await allowedTypes
            .Select(allowed => new { allowed.RelationshipTypeId, allowed.EntryType.Name })
            .ToListAsync();
        return rows.GroupBy(row => row.RelationshipTypeId)
            .ToDictionary(group => group.Key, group => group.Select(row => row.Name).Order().ToArray());
    }

    private async Task<Dictionary<int, string[]>> GetAllowedTypeNamesAsync(
        IQueryable<RelationshipTypeTargetEntryType> allowedTypes)
    {
        var rows = await allowedTypes
            .Select(allowed => new { allowed.RelationshipTypeId, allowed.EntryType.Name })
            .ToListAsync();
        return rows.GroupBy(row => row.RelationshipTypeId)
            .ToDictionary(group => group.Key, group => group.Select(row => row.Name).Order().ToArray());
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
