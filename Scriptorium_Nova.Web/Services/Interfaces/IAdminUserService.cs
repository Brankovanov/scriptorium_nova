using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IAdminUserService
{
	Task<IEnumerable<AdminUserListItemViewModel>> GetUsersAsync();

	Task<ServiceResult> LockAsync(string userId);

	Task<ServiceResult> UnlockAsync(string userId);

	Task<ServiceResult> SetAdministratorAsync(string userId, bool isAdministrator);
}