using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed partial class WorldStructureService : IWorldStructureService
{
    private readonly ApplicationDbContext context;
    private readonly IWorldAccessService worldAccess;

    public WorldStructureService(ApplicationDbContext context, IWorldAccessService worldAccess)
    {
        this.context = context;
        this.worldAccess = worldAccess;
    }

    public async Task<WorldGraphViewModel> GetGraphAsync(int worldId, int? entryId = null)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);

        IQueryable<Entry> entries = context.Entries.AsNoTracking().Where(entry => entry.WorldId == worldId);
        if (entryId.HasValue)
        {
            HashSet<int> neighborIds = await context.Relationships.AsNoTracking()
                .Where(relationship => relationship.WorldId == worldId &&
                    (relationship.SourceEntryId == entryId.Value || relationship.TargetEntryId == entryId.Value))
                .Select(relationship => relationship.SourceEntryId)
                .Concat(context.Relationships.AsNoTracking()
                    .Where(relationship => relationship.WorldId == worldId &&
                        (relationship.SourceEntryId == entryId.Value || relationship.TargetEntryId == entryId.Value))
                    .Select(relationship => relationship.TargetEntryId))
                .ToHashSetAsync();
            neighborIds.Add(entryId.Value);
            entries = entries.Where(entry => neighborIds.Contains(entry.Id));
        }

        var nodes = await entries
            .Select(entry => new WorldGraphNodeViewModel
            {
                Id = entry.Id,
                Label = entry.Name,
                EntryType = entry.EntryType.Name
            })
            .OrderBy(node => node.Label).ThenBy(node => node.Id)
            .ToListAsync();

        int[] nodeIds = nodes.Select(node => node.Id).ToArray();
        var edges = await context.Relationships.AsNoTracking()
            .Where(relationship => relationship.WorldId == worldId
                && nodeIds.Contains(relationship.SourceEntryId)
                && nodeIds.Contains(relationship.TargetEntryId))
            .Select(relationship => new WorldGraphEdgeViewModel
            {
                Source = relationship.SourceEntryId,
                Target = relationship.TargetEntryId,
                Label = relationship.RelationshipType.Name
            })
            .ToListAsync();

        return new WorldGraphViewModel { Nodes = nodes, Edges = edges };
    }

    public async Task<WorldConsistencyViewModel> GetConsistencyReportAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);
        World world = await context.Worlds.AsNoTracking().SingleAsync(candidate => candidate.Id == worldId);
        List<Entry> entries = await context.Entries.AsNoTracking()
            .Include(entry => entry.EntryType)
            .Where(entry => entry.WorldId == worldId)
            .ToListAsync();

        List<ConsistencyIssueViewModel> issues = [];
        foreach (IGrouping<string, Entry> duplicate in entries
            .GroupBy(entry => entry.NameNormalized)
            .Where(group => group.Count() > 1))
        {
            foreach (Entry entry in duplicate)
            {
                issues.Add(new ConsistencyIssueViewModel
                {
                    Category = "Duplicate name",
                    Message = $"'{entry.Name}' is duplicated in another entry.",
                    EntryId = entry.Id
                });
            }
        }

        Dictionary<string, Entry[]> names = entries
            .GroupBy(entry => entry.Name.ToLowerInvariant())
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        foreach (Entry entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Details))
            {
                continue;
            }

            foreach (Match match in CrossLinkRegex().Matches(entry.Details))
            {
                string name = match.Groups[1].Value.Trim();
                if (!names.TryGetValue(name.ToLowerInvariant(), out Entry[]? targets) || targets.Length == 0)
                {
                    issues.Add(new ConsistencyIssueViewModel
                    {
                        Category = "Broken cross-link",
                        Message = $"Unknown cross-link '{name}'.",
                        EntryId = entry.Id
                    });
                }
                else if (targets.Length > 1)
                {
                    issues.Add(new ConsistencyIssueViewModel
                    {
                        Category = "Ambiguous cross-link",
                        Message = $"Cross-link '{name}' matches multiple entries.",
                        EntryId = entry.Id
                    });
                }
            }

            if (entry.Status == EntryStatus.Draft &&
                entry.ModifiedOn.HasValue && entry.ModifiedOn.Value < DateTime.UtcNow.AddDays(-365))
            {
                issues.Add(new ConsistencyIssueViewModel
                {
                    Category = "Old draft",
                    Message = $"Draft '{entry.Name}' has not been modified in over a year.",
                    EntryId = entry.Id
                });
            }
        }

        return new WorldConsistencyViewModel
        {
            WorldId = world.Id,
            WorldName = world.Name,
            Issues = issues.OrderBy(issue => issue.Category).ThenBy(issue => issue.Message).ToList()
        };
    }

    [GeneratedRegex(@"\[\[([^\]\n]+)\]\]", RegexOptions.CultureInvariant)]
    private static partial Regex CrossLinkRegex();
}
