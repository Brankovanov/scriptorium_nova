using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Publishing;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class PublishingService : IPublishingService
{
    private static readonly Regex CrossLinkPattern = new(
        @"\[\[(?<name>[^\r\n]*?)\]\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly ApplicationDbContext context;
    private readonly IContentRenderer contentRenderer;
    private readonly IEntryMediaStorage? entryMediaStorage;

    public PublishingService(ApplicationDbContext context, IContentRenderer contentRenderer)
    {
        this.context = context;
        this.contentRenderer = contentRenderer;
    }

    public PublishingService(ApplicationDbContext context, IContentRenderer contentRenderer, IEntryMediaStorage entryMediaStorage)
    {
        this.context = context;
        this.contentRenderer = contentRenderer;
        this.entryMediaStorage = entryMediaStorage;
    }

    public async Task<IReadOnlyList<PublicWorldSummaryDto>> GetGalleryAsync() =>
        await context.Worlds
            .AsNoTracking()
            .Where(world => world.Visibility == WorldVisibility.Public)
            .OrderBy(world => world.Name)
            .ThenBy(world => world.Id)
            .Select(world => new PublicWorldSummaryDto
            {
                Slug = world.Slug,
                Name = world.Name,
                Description = world.Description,
                EntryCount = world.Entries.Count(entry => entry.IsPublished)
            })
            .ToListAsync();

    public async Task<PublicWorldDetailsDto?> GetWorldAsync(string slug, string? shareToken)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        if (world == null)
        {
            return null;
        }

        List<string> entryTypes = await context.EntryTypes
            .AsNoTracking()
            .Where(type => type.WorldId == world.Id
                && type.Entries.Any(entry => entry.WorldId == world.Id && entry.IsPublished))
            .OrderBy(type => type.Name)
            .Select(type => type.Name)
            .ToListAsync();

        List<PublicTagDto> tags = await GetTagsForWorldAsync(world.Id);

        return new PublicWorldDetailsDto
        {
            Slug = world.Slug,
            Name = world.Name,
            Description = world.Description,
            Visibility = world.Visibility,
            EntryTypes = entryTypes,
            Tags = tags
        };
    }

    public async Task<PagedResult<PublicEntrySummaryDto>?> GetEntriesAsync(
        string slug, string? shareToken, PublicEntryQuery query)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        if (world == null)
        {
            return null;
        }

        IQueryable<Entry> entries = context.Entries
            .AsNoTracking()
            .Where(entry => entry.WorldId == world.Id && entry.IsPublished);

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            string pattern = BuildSearchPattern(query.SearchTerm.Trim().ToLowerInvariant());
            entries = entries.Where(entry =>
                EF.Functions.Like(entry.Name.ToLower(), pattern, "\\") ||
                EF.Functions.Like(entry.Summary.ToLower(), pattern, "\\"));
        }

        if (!string.IsNullOrWhiteSpace(query.Tag))
        {
            string normalizedTag = UniqueNameNormalizer.Normalize(query.Tag.Trim());
            entries = entries.Where(entry => entry.EntryTags.Any(entryTag =>
                entryTag.Tag.NameNormalized == normalizedTag));
        }

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            string normalizedType = UniqueNameNormalizer.Normalize(query.Type.Trim());
            entries = entries.Where(entry => entry.EntryType.NameNormalized == normalizedType);
        }

        int pageSize = Math.Clamp(query.PageSize, 1, Paging.MaxPageSize);
        int totalCount = await entries.CountAsync();
        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        int page = Math.Clamp(query.Page, 1, Math.Max(totalPages, 1));

        List<PublicEntrySummaryDto> items = await entries
            .OrderBy(entry => entry.Name)
            .ThenBy(entry => entry.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(entry => new PublicEntrySummaryDto
            {
                Id = entry.Id,
                Name = entry.Name,
                Summary = entry.Summary,
                TypeName = entry.EntryType.Name
            })
            .ToListAsync();
        await PopulateTagsAsync(items);

        return new PagedResult<PublicEntrySummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<PublicEntryDto?> GetEntryAsync(string slug, string? shareToken, int entryId)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        if (world == null)
        {
            return null;
        }

        PublicEntryDto? entry = await context.Entries
            .AsNoTracking()
            .Where(candidate => candidate.WorldId == world.Id && candidate.Id == entryId && candidate.IsPublished)
            .Select(candidate => new PublicEntryDto
            {
                Id = candidate.Id,
                Name = candidate.Name,
                Summary = candidate.Summary,
                TypeName = candidate.EntryType.Name,
                TimelineEra = candidate.TimelineEra,
                TimelineYear = candidate.TimelineYear,
                TimelineMonth = candidate.TimelineMonth,
                TimelineDay = candidate.TimelineDay,
                RenderedDetails = candidate.Details
            })
            .FirstOrDefaultAsync();

        if (entry == null)
        {
            return null;
        }

        entry.Tags = await context.EntryTags
            .AsNoTracking()
            .Where(entryTag => entryTag.EntryId == entryId && entryTag.WorldId == world.Id
                && entryTag.Entry.WorldId == world.Id && entryTag.Entry.IsPublished)
            .OrderBy(entryTag => entryTag.Tag.Name)
            .Select(entryTag => entryTag.Tag.Name)
            .ToListAsync();
        entry.Relationships = await context.Relationships
            .AsNoTracking()
            .Where(relationship => relationship.WorldId == world.Id
                && (relationship.SourceEntryId == entryId || relationship.TargetEntryId == entryId)
                && relationship.SourceEntry.WorldId == world.Id
                && relationship.TargetEntry.WorldId == world.Id
                && relationship.RelationshipType.WorldId == world.Id
                && relationship.SourceEntry.IsPublished
                && relationship.TargetEntry.IsPublished)
            .OrderBy(relationship => relationship.SourceEntry.Name)
            .ThenBy(relationship => relationship.TargetEntry.Name)
            .Select(relationship => new PublicRelationshipDto
            {
                SourceEntryId = relationship.SourceEntryId,
                SourceEntryName = relationship.SourceEntry.Name,
                TargetEntryId = relationship.TargetEntryId,
                TargetEntryName = relationship.TargetEntry.Name,
                TypeName = relationship.RelationshipType.Name,
                InverseName = relationship.RelationshipType.InverseName
            })
            .ToListAsync();
        entry.Attributes = await context.AttributeValues
            .AsNoTracking()
            .Where(value => value.EntryId == entryId && value.Entry.IsPublished && value.Value != string.Empty)
            .OrderBy(value => value.Definition.Order)
            .ThenBy(value => value.Definition.Name)
            .Select(value => new PublicAttributeDto
            {
                Name = value.Definition.Name,
                Value = value.Value
            })
            .ToListAsync();
        entry.Media = await context.EntryMedia
            .AsNoTracking()
            .Where(media => media.WorldId == world.Id && media.EntryId == entryId)
            .OrderByDescending(media => media.IsCover)
            .ThenByDescending(media => media.CreatedOn)
            .ThenBy(media => media.Id)
            .Select(media => new PublicEntryMediaDto
            {
                Id = media.Id,
                IsCover = media.IsCover
            })
            .ToListAsync();
        entry.RenderedDetails = await RenderPublishedDetailsAsync(world, shareToken, entry.RenderedDetails);

        return entry;
    }

    public async Task<IReadOnlyList<PublicTagDto>?> GetTagsAsync(string slug, string? shareToken)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        return world == null ? null : await GetTagsForWorldAsync(world.Id);
    }

    public async Task<IReadOnlyList<PublicRelationshipDto>?> GetRelationshipsAsync(string slug, string? shareToken)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        if (world == null)
        {
            return null;
        }

        return await context.Relationships
            .AsNoTracking()
            .Where(relationship => relationship.WorldId == world.Id
                && relationship.SourceEntry.WorldId == world.Id
                && relationship.TargetEntry.WorldId == world.Id
                && relationship.RelationshipType.WorldId == world.Id
                && relationship.SourceEntry.IsPublished
                && relationship.TargetEntry.IsPublished)
            .OrderBy(relationship => relationship.SourceEntry.Name)
            .ThenBy(relationship => relationship.TargetEntry.Name)
            .ThenBy(relationship => relationship.RelationshipType.Name)
            .Select(relationship => new PublicRelationshipDto
            {
                SourceEntryId = relationship.SourceEntryId,
                SourceEntryName = relationship.SourceEntry.Name,
                TargetEntryId = relationship.TargetEntryId,
                TargetEntryName = relationship.TargetEntry.Name,
                TypeName = relationship.RelationshipType.Name,
                InverseName = relationship.RelationshipType.InverseName
            })
            .ToListAsync();
    }

    public async Task<PublicEntryMediaFileDto?> GetMediaAsync(
        string slug, string? shareToken, int entryId, int mediaId, bool thumbnail)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        if (world == null || entryMediaStorage == null)
        {
            return null;
        }

        EntryMedia? media = await context.EntryMedia
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.WorldId == world.Id
                && candidate.EntryId == entryId && candidate.Id == mediaId
                && candidate.Entry.WorldId == world.Id
                && candidate.Entry.IsPublished);
        if (media == null)
        {
            return null;
        }

        string fileName = thumbnail ? media.ThumbnailFileName : media.StoredFileName;
        EntryMediaFileViewModel? file = await entryMediaStorage.ReadAsync(
            world.Id, entryId, fileName, media.ContentType, media.OriginalFileName);
        return file == null
            ? null
            : new PublicEntryMediaFileDto
            {
                Bytes = file.Bytes,
                ContentType = file.ContentType,
                OriginalFileName = file.OriginalFileName
            };
    }

    public async Task<bool> IsOriginAllowedAsync(string slug, string? shareToken, string origin)
    {
        World? world = await FindWorldAsync(slug, shareToken);
        if (world == null || string.IsNullOrWhiteSpace(origin))
        {
            return false;
        }

        return WorldOrigin.Parse(world.AllowedOrigins).Contains(origin, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<World?> FindWorldAsync(string slug, string? shareToken)
    {
        World? world = await context.Worlds
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Slug == slug
                && candidate.Visibility != WorldVisibility.Private);

        if (world == null)
        {
            return null;
        }

        if (world.Visibility == WorldVisibility.Public)
        {
            return world;
        }

        if (string.IsNullOrEmpty(shareToken) || string.IsNullOrEmpty(world.ShareToken))
        {
            return null;
        }

        byte[] expected = Encoding.UTF8.GetBytes(world.ShareToken);
        byte[] provided = Encoding.UTF8.GetBytes(shareToken);
        return expected.Length == provided.Length
            && CryptographicOperations.FixedTimeEquals(expected, provided)
                ? world
                : null;
    }

    private async Task<List<PublicTagDto>> GetTagsForWorldAsync(int worldId) =>
        await context.Tags
            .AsNoTracking()
            .Where(tag => tag.WorldId == worldId && tag.EntryTags.Any(entryTag =>
                entryTag.Entry.WorldId == worldId && entryTag.Entry.IsPublished))
            .OrderBy(tag => tag.Name)
            .Select(tag => new PublicTagDto
            {
                Name = tag.Name,
                EntryCount = tag.EntryTags.Count(entryTag =>
                    entryTag.Entry.WorldId == worldId && entryTag.Entry.IsPublished)
            })
            .ToListAsync();

    private async Task PopulateTagsAsync(IEnumerable<PublicEntrySummaryDto> entries)
    {
        List<PublicEntrySummaryDto> items = entries.ToList();
        int[] entryIds = items.Select(entry => entry.Id).ToArray();
        var entryTags = await context.EntryTags
            .AsNoTracking()
            .Where(entryTag => entryIds.Contains(entryTag.EntryId) && entryTag.Entry.IsPublished)
            .OrderBy(entryTag => entryTag.Tag.Name)
            .Select(entryTag => new { entryTag.EntryId, entryTag.Tag.Name })
            .ToListAsync();
        Dictionary<int, IReadOnlyList<string>> tagsByEntry = entryTags
            .GroupBy(entryTag => entryTag.EntryId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(entryTag => entryTag.Name).ToList());

        foreach (PublicEntrySummaryDto entry in items)
        {
            if (tagsByEntry.TryGetValue(entry.Id, out IReadOnlyList<string>? tags))
            {
                entry.Tags = tags;
            }
        }
    }

    private async Task<string?> RenderPublishedDetailsAsync(World world, string? shareToken, string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return markdown;
        }

        MatchCollection matches = CrossLinkPattern.Matches(markdown);
        string[] names = matches
            .Select(match => match.Groups["name"].Value.Trim())
            .Where(name => name.Length > 0)
            .Select(UniqueNameNormalizer.Normalize)
            .Distinct()
            .ToArray();

        Dictionary<string, int?> entryIds = [];
        if (names.Length > 0)
        {
            var matchingEntries = await context.Entries
                .AsNoTracking()
                .Where(entry => entry.WorldId == world.Id && entry.IsPublished
                    && names.Contains(entry.NameNormalized))
                .Select(entry => new { entry.Id, entry.NameNormalized })
                .ToListAsync();
            entryIds = matchingEntries
                .GroupBy(entry => entry.NameNormalized)
                .ToDictionary(group => group.Key, group => group.Count() == 1
                    ? (int?)group.Single().Id
                    : null);
        }

        string linkedMarkdown = CrossLinkPattern.Replace(markdown, match =>
        {
            string name = match.Groups["name"].Value.Trim();
            if (name.Length == 0)
            {
                return match.Value;
            }

            string label = EscapeMarkdownLabel(name);
            string normalized = UniqueNameNormalizer.Normalize(name);
            string tokenQuery = world.Visibility == WorldVisibility.Unlisted
                ? $"?token={Uri.EscapeDataString(shareToken!)}"
                : string.Empty;
            return entryIds.TryGetValue(normalized, out int? id) && id.HasValue
                ? $"[{label}](/public/worlds/{world.Slug}/entries/{id.Value}{tokenQuery})"
                : $"[Missing page: {label}](#missing-page)";
        });

        return contentRenderer.Render(linkedMarkdown);
    }

    private static string BuildSearchPattern(string value)
    {
        string escaped = value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
        return $"%{escaped}%";
    }

    private static string EscapeMarkdownLabel(string label)
    {
        StringBuilder escaped = new(label.Length);
        foreach (char character in label)
        {
            if (character is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~')
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }
}
