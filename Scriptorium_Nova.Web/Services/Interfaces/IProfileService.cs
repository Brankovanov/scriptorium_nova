using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IProfileService
{
    Task<ProfileViewModel> GetAsync();
    Task<ServiceResult> UpdateDisplayNameAsync(string displayName);
    Task<ServiceResult> ChangePasswordAsync(string currentPassword, string newPassword);
}
