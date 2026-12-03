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

    public EntryService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task<IEnumerable<EntryListItemViewModel>> GetAllAsync(string? searchTerm = null, int? entryTypeId = null)
    {
        IQueryable<Entry> query = GetAccessibleEntries().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim().ToLower();
            query = query.Where(e => e.Name.ToLower().Contains(term));
        }

        if (entryTypeId.HasValue)
        {
            query = query.Where(e => e.EntryTypeId == entryTypeId.Value);
        }

        return await query
            .OrderBy(e => e.Name)
            .Select(e => new EntryListItemViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                EntryTypeName = e.EntryType.Name,
                CreatedOn = e.CreatedOn
            })
            .ToListAsync();
    }

    public async Task<PagedResult<EntryListItemViewModel>> GetPagedAsync(EntryQuery query)
    {
        IQueryable<Entry> entries = GetAccessibleEntries().AsNoTracking();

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
                CreatedOn = e.CreatedOn,
                EntryTypeId = e.EntryTypeId,
                EntryTypeName = e.EntryType.Name,
                NewNote = new NoteFormViewModel { EntryId = e.Id },
                Notes = e.Notes
                    .OrderByDescending(n => n.CreatedOn)
                    .Select(n => new NoteViewModel
                    {
                        Id = n.Id,
                        Title = n.Title,
                        Text = n.Text,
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
                EntryTypeId = e.EntryTypeId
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
                NotesCount = e.Notes.Count
            })
            .FirstOrDefaultAsync();
    }

    public async Task<int> CreateAsync(EntryFormViewModel model)
    {
        Entry entry = new Entry
        {
            Name = model.Name.Trim(),
            Summary = model.Summary.Trim(),
            Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim(),
            EntryTypeId = model.EntryTypeId,
            WorldId = await GetDefaultWorldIdAsync(),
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

        entry.Name = model.Name.Trim();
        entry.Summary = model.Summary.Trim();
        entry.Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim();
        entry.EntryTypeId = model.EntryTypeId;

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
                CreatedOn = e.CreatedOn
            })
            .ToListAsync();
    }

    public async Task<bool> NameExistsInTypeAsync(string name, int entryTypeId, int? excludeEntryId = null)
    {
        string trimmed = name.Trim();
        int worldId;

        if (excludeEntryId.HasValue)
        {
            int? existingWorldId = await GetWritableEntries()
                .Where(e => e.Id == excludeEntryId.Value)
                .Select(e => (int?)e.WorldId)
                .FirstOrDefaultAsync();

            if (!existingWorldId.HasValue)
            {
                return false;
            }

            worldId = existingWorldId.Value;
        }
        else
        {
            worldId = await GetDefaultWorldIdAsync();
        }

        return await context.Entries.AnyAsync(e =>
            e.WorldId == worldId &&
            e.EntryTypeId == entryTypeId &&
            e.Name == trimmed &&
            (excludeEntryId == null || e.Id != excludeEntryId));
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

    private async Task<int> GetDefaultWorldIdAsync()
    {
        string userId = currentUser.GetRequiredUserId();
        int? worldId = await context.WorldMembers
            .Where(member => member.UserId == userId && member.Role >= WorldRole.Author)
            .OrderByDescending(member => member.World.OwnerId == userId)
            .ThenBy(member => member.WorldId)
            .Select(member => (int?)member.WorldId)
            .FirstOrDefaultAsync();

        return worldId ?? throw new ForbiddenException("You do not have permission to create entries in a world.");
    }
}
