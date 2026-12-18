using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IEntryService
{
    Task<PagedResult<EntryListItemViewModel>> GetPagedAsync(EntryQuery query);

    Task<EntryDetailsViewModel?> GetDetailsAsync(int id);

    Task<EntryFormViewModel?> GetForEditAsync(int id);

    Task<EntryDeleteViewModel?> GetForDeleteAsync(int id);

    Task<int> CreateAsync(EntryFormViewModel model);

    Task<bool> EditAsync(int id, EntryFormViewModel model);

    Task<EntryRevisionHistoryViewModel?> GetRevisionHistoryAsync(int id);

    Task<EntryRevisionCompareViewModel?> CompareRevisionAsync(int id, int revisionId);

    Task<bool> RestoreRevisionAsync(int id, int revisionId);

    Task<bool> DeleteAsync(int id);

    Task<IEnumerable<EntryListItemViewModel>> GetRecentAsync(int count);

    Task<bool> NameExistsInTypeAsync(string name, int entryTypeId, int worldId, int? excludeEntryId = null);
}