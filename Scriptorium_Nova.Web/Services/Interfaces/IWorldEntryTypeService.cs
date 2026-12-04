using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldEntryTypeService
{
    Task<WorldEntryTypeIndexViewModel> GetAllAsync(int worldId);
    Task<EntryTypeFormViewModel> GetForCreateAsync(int worldId);
    Task<EntryTypeFormViewModel> GetForEditAsync(int worldId, int id);
    Task<ServiceResult> CreateAsync(int worldId, EntryTypeFormViewModel model);
    Task<ServiceResult> EditAsync(int worldId, int id, EntryTypeFormViewModel model);
    Task<EntryTypeDeleteViewModel> GetForDeleteAsync(int worldId, int id);
    Task<ServiceResult> DeleteAsync(int worldId, int id);
}
