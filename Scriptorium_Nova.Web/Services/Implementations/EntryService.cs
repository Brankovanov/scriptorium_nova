using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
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
            string term = query.SearchTerm.Trim().ToLower();
            entries = entries.Where(e => e.Name.ToLower().Contains(term));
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
        return await GetAccessibleEntries()
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EntryDetailsViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                Details = e.Details,
                Status = e.Status,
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
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<EntryFormViewModel?> GetForEditAsync(int id)
    {
        return await GetWritableEntries()
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EntryFormViewModel
            {
                Name = e.Name,
                Summary = e.Summary,
                Details = e.Details,
                Status = e.Status,
                EntryTypeId = e.EntryTypeId,
                WorldId = e.WorldId
            })
            .FirstOrDefaultAsync();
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
        await worldAccess.RequireRoleAsync(model.WorldId, WorldRole.Author);
        ValidateStatus(model.Status);
        await RequireWorldTypeAsync(model.WorldId, model.EntryTypeId);
        string name = model.Name.Trim();
        Entry entry = new Entry
        {
            Name = name,
            NameNormalized = UniqueNameNormalizer.Normalize(name),
            Summary = model.Summary.Trim(),
            Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim(),
            Status = model.Status,
            EntryTypeId = model.EntryTypeId,
            WorldId = model.WorldId,
            CreatedById = currentUser.GetRequiredUserId()
        };

        await context.Entries.AddAsync(entry);
        await context.SaveChangesAsync();

        return entry.Id;
    }

    public async Task<bool> EditAsync(int id, EntryFormViewModel model)
    {
        Entry? entry = await GetWritableEntries().FirstOrDefaultAsync(e => e.Id == id);

        if (entry == null)
        {
            return false;
        }

        await worldAccess.RequireRoleAsync(model.WorldId, WorldRole.Author);
        ValidateStatus(model.Status);
        await RequireWorldTypeAsync(model.WorldId, model.EntryTypeId);

        if ((entry.WorldId != model.WorldId || entry.EntryTypeId != model.EntryTypeId) &&
            await context.Relationships.AnyAsync(relationship =>
                relationship.SourceEntryId == id || relationship.TargetEntryId == id))
        {
            throw new InvalidEntryEditException(
                "Remove this entry's relationships before changing its world or type.");
        }

        entry.Name = model.Name.Trim();
        entry.NameNormalized = UniqueNameNormalizer.Normalize(entry.Name);
        entry.Summary = model.Summary.Trim();
        entry.Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim();
        entry.Status = model.Status;
        entry.EntryTypeId = model.EntryTypeId;
        entry.WorldId = model.WorldId;

        await context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        Entry? entry = await GetWritableEntries().FirstOrDefaultAsync(e => e.Id == id);

        if (entry == null)
        {
            return false;
        }

        List<Relationship> relationships = await context.Relationships
            .Where(relationship => relationship.SourceEntryId == id || relationship.TargetEntryId == id)
            .ToListAsync();
        context.Relationships.RemoveRange(relationships);
        context.Entries.Remove(entry);
        await context.SaveChangesAsync();

        return true;
    }

    public async Task<IEnumerable<EntryListItemViewModel>> GetRecentAsync(int count)
    {
        return await GetAccessibleEntries()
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
    }

    public async Task<bool> NameExistsInTypeAsync(string name, int entryTypeId, int worldId, int? excludeEntryId = null)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        string normalized = UniqueNameNormalizer.Normalize(name.Trim());
        return await context.Entries.AnyAsync(e =>
            e.WorldId == worldId &&
            e.EntryTypeId == entryTypeId &&
            e.NameNormalized == normalized &&
            (excludeEntryId == null || e.Id != excludeEntryId));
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
