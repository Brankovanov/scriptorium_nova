using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class RelationshipService : IRelationshipService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;

    public RelationshipService(
        ApplicationDbContext context,
        ICurrentUserService currentUser,
        IWorldAccessService worldAccess)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
    }

    public async Task<IReadOnlyList<EntryRelationshipViewModel>> GetForEntryAsync(int entryId)
    {
        Entry? entry = await GetAccessibleEntries()
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == entryId);

        if (entry == null)
        {
            return Array.Empty<EntryRelationshipViewModel>();
        }

        return await context.Relationships
            .AsNoTracking()
            .Where(relationship =>
                (relationship.SourceEntryId == entryId || relationship.TargetEntryId == entryId) &&
                relationship.WorldId == entry.WorldId &&
                relationship.SourceEntry.WorldId == entry.WorldId &&
                relationship.TargetEntry.WorldId == entry.WorldId &&
                relationship.RelationshipType.WorldId == entry.WorldId)
            .OrderBy(relationship => relationship.RelationshipType.Name)
            .ThenBy(relationship => relationship.Id)
            .Select(relationship => new EntryRelationshipViewModel
            {
                RelationshipId = relationship.Id,
                RelatedEntryId = relationship.SourceEntryId == entryId
                    ? relationship.TargetEntryId
                    : relationship.SourceEntryId,
                RelatedEntryName = relationship.SourceEntryId == entryId
                    ? relationship.TargetEntry.Name
                    : relationship.SourceEntry.Name,
                RelatedEntryTypeName = relationship.SourceEntryId == entryId
                    ? relationship.TargetEntry.EntryType.Name
                    : relationship.SourceEntry.EntryType.Name,
                RelationshipTypeName = relationship.SourceEntryId == entryId
                    ? relationship.RelationshipType.Name
                    : relationship.RelationshipType.InverseName ?? relationship.RelationshipType.Name,
                IsOutgoing = relationship.SourceEntryId == entryId
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<EntryRelationshipTypeOptionViewModel>> GetAddOptionsAsync(int entryId)
    {
        Entry? source = await GetAccessibleEntries()
            .AsNoTracking()
            .FirstOrDefaultAsync(entry => entry.Id == entryId);
        if (source == null)
        {
            return Array.Empty<EntryRelationshipTypeOptionViewModel>();
        }

        await worldAccess.RequireRoleAsync(source.WorldId, WorldRole.Author);
        List<RelationshipType> relationshipTypes = await context.RelationshipTypes
            .AsNoTracking()
            .Where(type => type.WorldId == source.WorldId)
            .Include(type => type.SourceEntryTypes)
            .Include(type => type.TargetEntryTypes)
            .OrderBy(type => type.Name)
            .ToListAsync();
        List<EntryRelationshipTargetViewModel> targets = await context.Entries
            .AsNoTracking()
            .Where(entry => entry.WorldId == source.WorldId && entry.Id != source.Id)
            .OrderBy(entry => entry.Name)
            .Select(entry => new EntryRelationshipTargetViewModel
            {
                Id = entry.Id,
                EntryTypeId = entry.EntryTypeId,
                Name = entry.Name,
                EntryTypeName = entry.EntryType.Name
            })
            .ToListAsync();
        var existingRelationships = await context.Relationships
            .AsNoTracking()
            .Where(relationship => relationship.SourceEntryId == source.Id)
            .Select(relationship => new { relationship.RelationshipTypeId, relationship.TargetEntryId })
            .ToListAsync();
        HashSet<(int RelationshipTypeId, int TargetEntryId)> existingTargets = existingRelationships
            .Select(relationship => (relationship.RelationshipTypeId, relationship.TargetEntryId))
            .ToHashSet();

        return relationshipTypes
            .Where(type => type.SourceEntryTypes.Count == 0 ||
                type.SourceEntryTypes.Any(allowed => allowed.EntryTypeId == source.EntryTypeId))
            .Select(type => new EntryRelationshipTypeOptionViewModel
            {
                Id = type.Id,
                Name = type.Name,
                Targets = targets.Where(target =>
                    (type.TargetEntryTypes.Count == 0 ||
                        type.TargetEntryTypes.Any(allowed => allowed.EntryTypeId == target.EntryTypeId)) &&
                    !existingTargets.Contains((type.Id, target.Id))).ToList()
            })
            .Where(option => option.Targets.Count > 0)
            .ToList();
    }

    public async Task<int> AddAsync(int sourceEntryId, int targetEntryId, int relationshipTypeId)
    {
        Entry? source = await GetAccessibleEntries().FirstOrDefaultAsync(entry => entry.Id == sourceEntryId);
        if (source == null)
        {
            throw new NotFoundException($"Entry {sourceEntryId} was not found.");
        }

        await worldAccess.RequireRoleAsync(source.WorldId, WorldRole.Author);

        if (sourceEntryId == targetEntryId)
        {
            throw new InvalidRelationshipException("An entry cannot be related to itself.");
        }

        Entry? target = await context.Entries
            .FirstOrDefaultAsync(entry => entry.Id == targetEntryId && entry.WorldId == source.WorldId);
        if (target == null)
        {
            throw new NotFoundException("The target entry was not found in this world.");
        }

        RelationshipType? relationshipType = await context.RelationshipTypes
            .FirstOrDefaultAsync(type => type.Id == relationshipTypeId && type.WorldId == source.WorldId);
        if (relationshipType == null)
        {
            throw new NotFoundException("The relationship type was not found in this world.");
        }

        await RequireAllowedTypeAsync(
            context.RelationshipTypeSourceEntryTypes,
            relationshipTypeId,
            source.WorldId,
            source.EntryTypeId,
            "source");
        await RequireAllowedTypeAsync(
            context.RelationshipTypeTargetEntryTypes,
            relationshipTypeId,
            source.WorldId,
            target.EntryTypeId,
            "target");

        bool duplicate = await context.Relationships.AnyAsync(relationship =>
            relationship.SourceEntryId == sourceEntryId &&
            relationship.TargetEntryId == targetEntryId &&
            relationship.RelationshipTypeId == relationshipTypeId);
        if (duplicate)
        {
            throw new InvalidRelationshipException("This relationship already exists.");
        }

        Relationship relationship = new()
        {
            SourceEntryId = sourceEntryId,
            TargetEntryId = targetEntryId,
            RelationshipTypeId = relationshipTypeId,
            WorldId = source.WorldId
        };

        await context.Relationships.AddAsync(relationship);
        await context.SaveChangesAsync();
        return relationship.Id;
    }

    public async Task<bool> RemoveAsync(int relationshipId)
    {
        Relationship? relationship = await context.Relationships.FirstOrDefaultAsync(candidate =>
            candidate.Id == relationshipId &&
            context.WorldMembers.Any(member =>
                member.WorldId == candidate.WorldId && member.UserId == currentUser.UserId));

        if (relationship == null)
        {
            return false;
        }

        await worldAccess.RequireRoleAsync(relationship.WorldId, WorldRole.Author);
        context.Relationships.Remove(relationship);
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = relationship.WorldId,
            ActorId = currentUser.GetRequiredUserId(),
            Action = "relationship.deleted",
            Detail = $"Relationship ID: {relationship.Id}"
        });
        await context.SaveChangesAsync();
        return true;
    }

    private async Task RequireAllowedTypeAsync(
        IQueryable<RelationshipTypeSourceEntryType> allowedTypes,
        int relationshipTypeId,
        int worldId,
        int entryTypeId,
        string side)
    {
        int[] configuredTypes = await allowedTypes
            .Where(allowed => allowed.RelationshipTypeId == relationshipTypeId && allowed.WorldId == worldId)
            .Select(allowed => allowed.EntryTypeId)
            .ToArrayAsync();

        if (configuredTypes.Length > 0 && !configuredTypes.Contains(entryTypeId))
        {
            throw new InvalidRelationshipException($"The selected entry type is not allowed as the {side} of this relationship.");
        }
    }

    private async Task RequireAllowedTypeAsync(
        IQueryable<RelationshipTypeTargetEntryType> allowedTypes,
        int relationshipTypeId,
        int worldId,
        int entryTypeId,
        string side)
    {
        int[] configuredTypes = await allowedTypes
            .Where(allowed => allowed.RelationshipTypeId == relationshipTypeId && allowed.WorldId == worldId)
            .Select(allowed => allowed.EntryTypeId)
            .ToArrayAsync();

        if (configuredTypes.Length > 0 && !configuredTypes.Contains(entryTypeId))
        {
            throw new InvalidRelationshipException($"The selected entry type is not allowed as the {side} of this relationship.");
        }
    }

    private IQueryable<Entry> GetAccessibleEntries()
    {
        string? userId = currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return context.Entries.Where(_ => false);
        }

        return context.Entries.Where(entry => context.WorldMembers.Any(member =>
            member.WorldId == entry.WorldId && member.UserId == userId));
    }
}
