using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Comments;
using Scriptorium_Nova.Web.ViewModels.Notes;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class EntryService : IEntryService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;

    public EntryService(ApplicationDbContext context, ICurrentUserService currentUser, IWorldAccessService worldAccess)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
    }

    public async Task<PagedResult<EntryListItemViewModel>> GetPagedAsync(EntryQuery query)
    {
        IQueryable<Entry> entries = GetAccessibleEntries().AsNoTracking();

        if (query.WorldId.HasValue)
        {
            await worldAccess.RequireRoleAsync(query.WorldId.Value, WorldRole.Reader);
            entries = entries.Where(e => e.WorldId == query.WorldId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            string pattern = BuildSearchPattern(query.SearchTerm.Trim().ToLowerInvariant());
            entries = entries.Where(e =>
                EF.Functions.Like(e.Name.ToLower(), pattern, "\\") ||
                EF.Functions.Like(e.Summary.ToLower(), pattern, "\\"));
        }

        if (!string.IsNullOrWhiteSpace(query.Tag))
        {
            string normalizedTag = UniqueNameNormalizer.Normalize(query.Tag.Trim());
            entries = entries.Where(e => e.EntryTags.Any(entryTag =>
                entryTag.Tag.NameNormalized == normalizedTag));
        }

        if (query.Status.HasValue)
        {
            entries = entries.Where(e => e.Status == query.Status.Value);
        }

        if (query.EntryTypeId.HasValue)
        {
            entries = entries.Where(e => e.EntryTypeId == query.EntryTypeId.Value);
        }

        int pageSize = Math.Clamp(query.PageSize, 1, Paging.MaxPageSize);
        int totalCount = await entries.CountAsync();
        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        int page = Math.Clamp(query.Page, 1, Math.Max(totalPages, 1));

        // A unique tie-breaker (Id) keeps the order stable, so pages never overlap or skip rows.
        IOrderedQueryable<Entry> ordered = query.Sort == EntrySortOrder.Newest
            ? entries.OrderByDescending(e => e.CreatedOn).ThenByDescending(e => e.Id)
            : entries.OrderBy(e => e.Name).ThenBy(e => e.Id);

        List<EntryListItemViewModel> items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new EntryListItemViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                EntryTypeName = e.EntryType.Name,
                Status = e.Status,
                WorldId = e.WorldId,
                WorldName = e.World.Name,
                CanEdit = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                CanDelete = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                CreatedOn = e.CreatedOn
            })
            .ToListAsync();
        await PopulateTagsAsync(items);

        return new PagedResult<EntryListItemViewModel>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<EntryDetailsViewModel?> GetDetailsAsync(int id)
    {
        EntryDetailsViewModel? model = await GetAccessibleEntries()
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EntryDetailsViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                Details = e.Details,
                Status = e.Status,
                IsPublished = e.IsPublished,
                TimelineEra = e.TimelineEra,
                TimelineYear = e.TimelineYear,
                TimelineMonth = e.TimelineMonth,
                TimelineDay = e.TimelineDay,
                CanPublish = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role == WorldRole.Owner),
                CreatedOn = e.CreatedOn,
                EntryTypeId = e.EntryTypeId,
                EntryTypeName = e.EntryType.Name,
                WorldId = e.WorldId,
                WorldName = e.World.Name,
                CanEdit = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                CanDelete = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                CanAddNote = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                NewNote = new NoteFormViewModel { EntryId = e.Id },
                Notes = e.Notes
                    .OrderByDescending(n => n.CreatedOn)
                    .Select(n => new NoteViewModel
                    {
                        Id = n.Id,
                        Title = n.Title,
                        Text = n.Text,
                        CanDelete = context.WorldMembers.Any(m => m.WorldId == n.Entry.WorldId &&
                            m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                        CreatedOn = n.CreatedOn
                    })
                    .ToList(),
                NewComment = new CommentFormViewModel { EntryId = e.Id }
            })
            .FirstOrDefaultAsync();

        if (model != null)
        {
            model.Tags = await GetTagNamesAsync(id);
            string? userId = currentUser.UserId;
            model.Comments = await context.Comments.AsNoTracking()
                .Where(comment => comment.EntryId == id && context.WorldMembers.Any(member =>
                    member.WorldId == comment.Entry.WorldId && member.UserId == userId))
                .OrderBy(comment => comment.CreatedOn).ThenBy(comment => comment.Id)
                .Select(comment => new CommentViewModel
                {
                    Id = comment.Id,
                    AuthorName = comment.Author.DisplayName,
                    Text = comment.Text,
                    CreatedOn = comment.CreatedOn,
                    CanDelete = comment.AuthorId == userId || context.WorldMembers.Any(member =>
                        member.WorldId == comment.Entry.WorldId && member.UserId == userId && member.Role == WorldRole.Owner)
                }).ToListAsync();
        }

        return model;
    }

    public async Task<EntryFormViewModel?> GetForEditAsync(int id)
    {
        EntryFormViewModel? model = await GetWritableEntries()
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EntryFormViewModel
            {
                Name = e.Name,
                Summary = e.Summary,
                Details = e.Details,
                Status = e.Status,
                IsPublished = e.IsPublished,
                TimelineEra = e.TimelineEra,
                TimelineYear = e.TimelineYear,
                TimelineMonth = e.TimelineMonth,
                TimelineDay = e.TimelineDay,
                RowVersion = e.RowVersion,
                CanPublish = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role == WorldRole.Owner),
                EntryTypeId = e.EntryTypeId,
                WorldId = e.WorldId
            })
            .FirstOrDefaultAsync();

        if (model != null)
        {
            List<string> tags = await context.EntryTags
                .AsNoTracking()
                .Where(entryTag => entryTag.EntryId == id)
                .Select(entryTag => entryTag.Tag.Name)
                .OrderBy(name => name)
                .ToListAsync();
            model.TagInput = string.Join(", ", tags);
        }

        return model;
    }

    public async Task<EntryDeleteViewModel?> GetForDeleteAsync(int id)
    {
        return await GetWritableEntries()
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EntryDeleteViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                EntryTypeName = e.EntryType.Name,
                WorldId = e.WorldId,
                WorldName = e.World.Name,
                NotesCount = e.Notes.Count
            })
            .FirstOrDefaultAsync();
    }

    public async Task<int> CreateAsync(EntryFormViewModel model)
    {
        WorldRole role = await worldAccess.RequireRoleAsync(model.WorldId, WorldRole.Author);
        ValidateStatus(model.Status);
        string? changeNote = ValidateChangeNote(model.ChangeNote);
        List<string> tags = ParseTags(model.TagInput);
        await RequireWorldTypeAsync(model.WorldId, model.EntryTypeId);
        string name = model.Name.Trim();
        Entry entry = new Entry
        {
            Name = name,
            NameNormalized = UniqueNameNormalizer.Normalize(name),
            Summary = model.Summary.Trim(),
            Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim(),
            Status = model.Status,
            IsPublished = role == WorldRole.Owner && model.IsPublished,
            TimelineEra = model.TimelineEra,
            TimelineYear = model.TimelineYear,
            TimelineMonth = model.TimelineMonth,
            TimelineDay = model.TimelineDay,
            EntryTypeId = model.EntryTypeId,
            WorldId = model.WorldId,
            CreatedById = currentUser.GetRequiredUserId()
        };

        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Entries.AddAsync(entry);
        await context.SaveChangesAsync();
        await SyncTagsAsync(entry.Id, model.WorldId, tags);
        AddRevision(entry, changeNote);
        if (entry.IsPublished)
        {
            context.ActivityLogEntries.Add(new ActivityLogEntry
            {
                WorldId = entry.WorldId,
                ActorId = currentUser.GetRequiredUserId(),
                Action = "entry.publication_changed",
                Detail = $"Entry ID: {entry.Id}; Published: True"
            });
        }
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        return entry.Id;
    }

    public async Task<bool> EditAsync(int id, EntryFormViewModel model)
    {
        Entry? entry = await GetWritableEntries().FirstOrDefaultAsync(e => e.Id == id);

        if (entry == null)
        {
            return false;
        }

        WorldRole role = await worldAccess.RequireRoleAsync(model.WorldId, WorldRole.Author);
        ValidateStatus(model.Status);
        string? changeNote = ValidateChangeNote(model.ChangeNote);
        List<string> tags = ParseTags(model.TagInput);
        await RequireWorldTypeAsync(model.WorldId, model.EntryTypeId);

        if (entry.WorldId != model.WorldId &&
            await context.EntryTags.AnyAsync(entryTag => entryTag.EntryId == id))
        {
            throw new InvalidEntryEditException(
                "Remove this entry's tags before moving it to another world.");
        }

        if (entry.WorldId != model.WorldId &&
            await context.EntryMedia.AnyAsync(media => media.EntryId == id))
        {
            throw new InvalidEntryEditException(
                "Remove this entry's media before moving it to another world.");
        }

        if ((entry.WorldId != model.WorldId || entry.EntryTypeId != model.EntryTypeId) &&
            await context.Relationships.IgnoreQueryFilters().AnyAsync(relationship =>
                relationship.SourceEntryId == id || relationship.TargetEntryId == id))
        {
            throw new InvalidEntryEditException(
                "Remove this entry's relationships before changing its world or type.");
        }

        if (!model.RowVersion.HasValue || model.RowVersion.Value != entry.RowVersion)
        {
            throw new EntryConcurrencyException();
        }

        bool wasPublished = entry.IsPublished;
        int originalWorldId = entry.WorldId;
        entry.Name = model.Name.Trim();
        entry.NameNormalized = UniqueNameNormalizer.Normalize(entry.Name);
        entry.Summary = model.Summary.Trim();
        entry.Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim();
        entry.Status = model.Status;
        entry.TimelineEra = model.TimelineEra;
        entry.TimelineYear = model.TimelineYear;
        entry.TimelineMonth = model.TimelineMonth;
        entry.TimelineDay = model.TimelineDay;
        if (role == WorldRole.Owner)
        {
            entry.IsPublished = model.IsPublished;
        }
        else if (entry.WorldId != model.WorldId)
        {
            entry.IsPublished = false;
        }
        entry.EntryTypeId = model.EntryTypeId;
        entry.WorldId = model.WorldId;
        if (wasPublished != entry.IsPublished || (wasPublished && originalWorldId != entry.WorldId))
        {
            context.ActivityLogEntries.Add(new ActivityLogEntry
            {
                WorldId = originalWorldId,
                ActorId = currentUser.GetRequiredUserId(),
                Action = "entry.publication_changed",
                Detail = $"Entry ID: {entry.Id}; Published: {entry.IsPublished}; Destination world ID: {entry.WorldId}"
            });
        }

        await SyncTagsAsync(entry.Id, model.WorldId, tags);
        AddRevision(entry, changeNote);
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

    public async Task<EntryRevisionHistoryViewModel?> GetRevisionHistoryAsync(int id)
    {
        Entry? entry = await GetWritableEntries()
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (entry == null)
        {
            return null;
        }

        await worldAccess.RequireRoleAsync(entry.WorldId, WorldRole.Author);
        List<EntryRevision> revisions = await context.EntryRevisions
            .AsNoTracking()
            .Include(revision => revision.Author)
            .Where(revision => revision.EntryId == id)
            .OrderByDescending(revision => revision.RecordedOn)
            .ThenByDescending(revision => revision.Id)
            .ToListAsync();
        foreach (int worldId in revisions.Select(revision => revision.WorldId).Distinct())
        {
            await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        }

        return new EntryRevisionHistoryViewModel
        {
            EntryId = entry.Id,
            EntryName = entry.Name,
            Revisions = revisions.Select(ToRevisionItem).ToList()
        };
    }

    public async Task<EntryRevisionCompareViewModel?> CompareRevisionAsync(int id, int revisionId)
    {
        Entry? entry = await GetWritableEntries()
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (entry == null)
        {
            return null;
        }

        EntryRevision? revision = await context.EntryRevisions
            .AsNoTracking()
            .Include(candidate => candidate.Author)
            .FirstOrDefaultAsync(candidate => candidate.Id == revisionId && candidate.EntryId == id);
        if (revision == null)
        {
            return null;
        }

        await worldAccess.RequireRoleAsync(entry.WorldId, WorldRole.Author);
        await worldAccess.RequireRoleAsync(revision.WorldId, WorldRole.Author);

        return new EntryRevisionCompareViewModel
        {
            EntryId = entry.Id,
            EntryName = entry.Name,
            Revision = ToRevisionItem(revision),
            CurrentName = entry.Name,
            CurrentSummary = entry.Summary,
            CurrentDetails = entry.Details,
            CurrentStatus = entry.Status
        };
    }

    public async Task<bool> RestoreRevisionAsync(int id, int revisionId)
    {
        Entry? entry = await GetWritableEntries().FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (entry == null)
        {
            return false;
        }

        EntryRevision? revision = await context.EntryRevisions
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == revisionId && candidate.EntryId == id);
        if (revision == null)
        {
            return false;
        }

        await worldAccess.RequireRoleAsync(entry.WorldId, WorldRole.Author);
        await worldAccess.RequireRoleAsync(revision.WorldId, WorldRole.Author);

        string restoredName = revision.Name.Trim();
        string normalizedName = UniqueNameNormalizer.Normalize(restoredName);
        bool nameExists = await context.Entries.IgnoreQueryFilters().AnyAsync(candidate =>
            candidate.Id != id &&
            candidate.WorldId == entry.WorldId &&
            candidate.EntryTypeId == entry.EntryTypeId &&
            candidate.NameNormalized == normalizedName);
        if (nameExists)
        {
            throw new InvalidEntryEditException("The revision cannot be restored because another entry in this world and type uses its name.");
        }

        entry.Name = restoredName;
        entry.NameNormalized = normalizedName;
        entry.Summary = revision.Summary;
        entry.Details = revision.Details;
        entry.Status = revision.Status;
        AddRevision(entry, $"Restored revision {revision.Id}");
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = entry.WorldId,
            ActorId = currentUser.GetRequiredUserId(),
            Action = "entry.revision_restored",
            Detail = $"Entry ID: {entry.Id}; Revision ID: {revision.Id}"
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

    public async Task<bool> DeleteAsync(int id)
    {
        Entry? entry = await GetWritableEntries().FirstOrDefaultAsync(e => e.Id == id);

        if (entry == null)
        {
            return false;
        }

        entry.DeletedOn = DateTime.UtcNow;
        entry.IsPublished = false;
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = entry.WorldId,
            ActorId = currentUser.GetRequiredUserId(),
            Action = "entry.deleted",
            Detail = $"Entry ID: {entry.Id}"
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

    public async Task<IEnumerable<EntryListItemViewModel>> GetRecentAsync(int count)
    {
        List<EntryListItemViewModel> items = await GetAccessibleEntries()
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedOn)
            .ThenByDescending(e => e.Id)
            .Take(count)
            .Select(e => new EntryListItemViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                EntryTypeName = e.EntryType.Name,
                Status = e.Status,
                WorldId = e.WorldId,
                WorldName = e.World.Name,
                CanEdit = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                CanDelete = context.WorldMembers.Any(m => m.WorldId == e.WorldId &&
                    m.UserId == currentUser.UserId && m.Role >= WorldRole.Author),
                CreatedOn = e.CreatedOn
            })
            .ToListAsync();
        await PopulateTagsAsync(items);
        return items;
    }

    public async Task<bool> NameExistsInTypeAsync(string name, int entryTypeId, int worldId, int? excludeEntryId = null)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        string normalized = UniqueNameNormalizer.Normalize(name.Trim());
        return await context.Entries.IgnoreQueryFilters().AnyAsync(e =>
            e.WorldId == worldId &&
            e.EntryTypeId == entryTypeId &&
            e.NameNormalized == normalized &&
            (excludeEntryId == null || e.Id != excludeEntryId));
    }

    private static string BuildSearchPattern(string term)
    {
        string escapedTerm = term
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
        return $"%{escapedTerm}%";
    }

    private async Task PopulateTagsAsync(IReadOnlyCollection<EntryListItemViewModel> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        int[] entryIds = entries.Select(entry => entry.Id).ToArray();
        var rows = await context.EntryTags
            .AsNoTracking()
            .Where(entryTag => entryIds.Contains(entryTag.EntryId))
            .Select(entryTag => new { entryTag.EntryId, entryTag.Tag.Name })
            .ToListAsync();
        Dictionary<int, string[]> tagsByEntry = rows
            .GroupBy(item => item.EntryId)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Name).Order().ToArray());

        foreach (EntryListItemViewModel entry in entries)
        {
            entry.Tags = tagsByEntry.GetValueOrDefault(entry.Id) ?? [];
        }
    }

    private async Task<IReadOnlyList<string>> GetTagNamesAsync(int entryId) => await context.EntryTags
        .AsNoTracking()
        .Where(entryTag => entryTag.EntryId == entryId)
        .Select(entryTag => entryTag.Tag.Name)
        .OrderBy(name => name)
        .ToListAsync();

    private static List<string> ParseTags(string? tagInput)
    {
        if ((tagInput?.Length ?? 0) > EntityValidation.Tag.InputMaxLength)
        {
            throw new InvalidEntryTagsException(
                $"Tag input cannot exceed {EntityValidation.Tag.InputMaxLength} characters.");
        }

        List<string> tags = [];
        HashSet<string> normalizedTags = new(StringComparer.Ordinal);
        foreach (string part in (tagInput ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string tag = part.Trim().Normalize().ToLowerInvariant();
            if (tag.Length == 0)
            {
                continue;
            }
            if (tag.Length > EntityValidation.Tag.NameMaxLength)
            {
                throw new InvalidEntryTagsException(
                    $"Each tag must be {EntityValidation.Tag.NameMaxLength} characters or fewer.");
            }

            if (normalizedTags.Add(UniqueNameNormalizer.Normalize(tag)))
            {
                tags.Add(tag);
                if (tags.Count > EntityValidation.Tag.MaxTagsPerEntry)
                {
                    throw new InvalidEntryTagsException(
                        $"An entry can have at most {EntityValidation.Tag.MaxTagsPerEntry} tags.");
                }
            }
        }

        return tags;
    }

    private async Task SyncTagsAsync(int entryId, int worldId, IReadOnlyList<string> tagNames)
    {
        HashSet<string> normalizedNames = tagNames
            .Select(UniqueNameNormalizer.Normalize)
            .ToHashSet(StringComparer.Ordinal);
        List<EntryTag> existingLinks = await context.EntryTags
            .Include(entryTag => entryTag.Tag)
            .Where(entryTag => entryTag.EntryId == entryId)
            .ToListAsync();
        foreach (EntryTag link in existingLinks)
        {
            if (!normalizedNames.Contains(link.Tag.NameNormalized))
            {
                context.EntryTags.Remove(link);
            }
        }

        if (tagNames.Count == 0)
        {
            return;
        }

        Dictionary<string, Tag> tagsByName = existingLinks
            .Where(link => normalizedNames.Contains(link.Tag.NameNormalized))
            .ToDictionary(link => link.Tag.NameNormalized, link => link.Tag, StringComparer.Ordinal);
        string[] missingNames = normalizedNames.Where(name => !tagsByName.ContainsKey(name)).ToArray();
        List<Tag> existingTags = await context.Tags
            .Where(tag => tag.WorldId == worldId && missingNames.Contains(tag.NameNormalized))
            .ToListAsync();
        foreach (Tag tag in existingTags)
        {
            tagsByName.Add(tag.NameNormalized, tag);
        }

        HashSet<string> existingLinkNames = existingLinks
            .Select(link => link.Tag.NameNormalized)
            .ToHashSet(StringComparer.Ordinal);
        foreach (string name in tagNames)
        {
            string normalizedName = UniqueNameNormalizer.Normalize(name);
            if (!tagsByName.TryGetValue(normalizedName, out Tag? tag))
            {
                tag = new Tag { WorldId = worldId, Name = name };
                context.Tags.Add(tag);
                tagsByName.Add(normalizedName, tag);
            }

            if (existingLinkNames.Add(normalizedName))
            {
                context.EntryTags.Add(new EntryTag { EntryId = entryId, WorldId = worldId, Tag = tag });
            }
        }
    }

    private void AddRevision(Entry entry, string? changeNote)
    {
        context.EntryRevisions.Add(new EntryRevision
        {
            EntryId = entry.Id,
            WorldId = entry.WorldId,
            Name = entry.Name,
            Summary = entry.Summary,
            Details = entry.Details,
            Status = entry.Status,
            AuthorId = currentUser.GetRequiredUserId(),
            RecordedOn = DateTime.UtcNow,
            ChangeNote = changeNote
        });
    }

    private static EntryRevisionItemViewModel ToRevisionItem(EntryRevision revision) => new()
    {
        Id = revision.Id,
        RecordedOn = revision.RecordedOn,
        AuthorName = revision.Author?.DisplayName,
        ChangeNote = revision.ChangeNote,
        IsBaseline = revision.IsBaseline,
        Name = revision.Name,
        Summary = revision.Summary,
        Details = revision.Details,
        Status = revision.Status
    };

    private static string? ValidateChangeNote(string? changeNote)
    {
        if (changeNote?.Length > EntityValidation.EntryRevision.ChangeNoteMaxLength)
        {
            throw new InvalidEntryEditException($"Change note cannot exceed {EntityValidation.EntryRevision.ChangeNoteMaxLength} characters.");
        }

        return string.IsNullOrWhiteSpace(changeNote) ? null : changeNote.Trim();
    }

    private static void ValidateStatus(EntryStatus status)
    {
        if (!Enum.IsDefined(typeof(EntryStatus), status))
        {
            throw new InvalidEntryStatusException();
        }
    }

    private async Task RequireWorldTypeAsync(int worldId, int entryTypeId)
    {
        if (!await context.EntryTypes.AnyAsync(type => type.Id == entryTypeId && type.WorldId == worldId))
        {
            throw new NotFoundException("The selected entry type does not belong to this world.");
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

    private IQueryable<Entry> GetWritableEntries()
    {
        string? userId = currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return context.Entries.Where(_ => false);
        }

        return context.Entries.Where(entry => context.WorldMembers.Any(member =>
            member.WorldId == entry.WorldId && member.UserId == userId && member.Role >= WorldRole.Author));
    }
}
