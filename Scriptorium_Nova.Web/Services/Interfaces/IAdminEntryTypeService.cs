using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IAdminEntryTypeService
{
	Task<IEnumerable<AdminEntryTypeListItemViewModel>> GetAllAsync();

	Task<AdminEntryTypeFormViewModel> GetForEditAsync(int id);

	Task<ServiceResult> CreateAsync(AdminEntryTypeFormViewModel model);

	Task<ServiceResult> EditAsync(int id, AdminEntryTypeFormViewModel model);

	Task<AdminEntryTypeDeleteViewModel> GetForDeleteAsync(int id);

	Task<ServiceResult> DeleteAsync(int id);
}