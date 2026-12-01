using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IAdminWorldService
{
	Task<IEnumerable<AdminWorldListItemViewModel>> GetAllAsync();

	Task<AdminWorldDeleteViewModel> GetForDeleteAsync(int id);

	Task<ServiceResult> DeleteAsync(int id);
}