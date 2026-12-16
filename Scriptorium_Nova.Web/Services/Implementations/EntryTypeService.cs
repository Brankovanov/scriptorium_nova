using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class EntryTypeService : IEntryTypeService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;

    public EntryTypeService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task<IEnumerable<EntryTypeSelectViewModel>> GetAllAsync()
    {
        return await GetAccessibleTypes()
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new EntryTypeSelectViewModel
            {
                Id = t.Id,
                Name = t.Name,
                WorldId = t.WorldId,
                WorldName = t.World.Name
            })
            .ToListAsync();
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await GetAccessibleTypes().AnyAsync(t => t.Id == id);
    }

    public async Task<IEnumerable<EntryTypeListItemViewModel>> GetAllWithCountAsync()
    {
        return await GetAccessibleTypes()
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new EntryTypeListItemViewModel
            {
                Id = t.Id,
                Name = t.Name,
                Description = t.Description,
                WorldId = t.WorldId,
                WorldName = t.World.Name,
                EntriesCount = context.Entries.Count(e => e.EntryTypeId == t.Id &&
                    context.WorldMembers.Any(m => m.WorldId == e.WorldId && m.UserId == currentUser.UserId))
            })
            .ToListAsync();
    }

    public async Task<EntryTypeDetailsViewModel?> GetDetailsAsync(int id)
    {
        var entryType = await GetAccessibleTypes()
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new { t.Id, t.Name, t.Description, t.WorldId, WorldName = t.World.Name })
            .FirstOrDefaultAsync();

        if (entryType == null)
        {
            return null;
        }

        IEnumerable<EntryListItemViewModel> entries = await GetAccessibleEntries()
            .AsNoTracking()
            .Where(e => e.EntryTypeId == id)
            .OrderBy(e => e.Name)
            .Select(e => new EntryListItemViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                EntryTypeName = entryType.Name,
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

        return new EntryTypeDetailsViewModel
        {
            Id = entryType.Id,
            Name = entryType.Name,
            Description = entryType.Description,
            WorldId = entryType.WorldId,
            WorldName = entryType.WorldName,
            Entries = entries
        };
    }

    private IQueryable<EntryType> GetAccessibleTypes() => context.EntryTypes.Where(type =>
        context.WorldMembers.Any(member => member.WorldId == type.WorldId && member.UserId == currentUser.UserId));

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
