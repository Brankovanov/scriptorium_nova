using Microsoft.AspNetCore.Identity;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> users;
    private readonly ICurrentUserService currentUser;

    public ProfileService(UserManager<ApplicationUser> users, ICurrentUserService currentUser)
    {
        this.users = users;
        this.currentUser = currentUser;
    }

    public async Task<ProfileViewModel> GetAsync()
    {
        ApplicationUser user = await RequireUserAsync();
        return new ProfileViewModel
        {
            DisplayName = user.DisplayName,
            Email = user.Email,
            EmailConfirmed = user.EmailConfirmed,
            Roles = await users.GetRolesAsync(user)
        };
    }

    public async Task<ServiceResult> UpdateDisplayNameAsync(string displayName)
    {
        ApplicationUser user = await RequireUserAsync();
        string name = displayName.Trim();
        if (name.Length < EntityValidation.User.DisplayNameMinLength ||
            name.Length > EntityValidation.User.DisplayNameMaxLength)
        {
            return ServiceResult.Failure($"Display name must be between {EntityValidation.User.DisplayNameMinLength} and {EntityValidation.User.DisplayNameMaxLength} characters.");
        }

        user.DisplayName = name;
        IdentityResult result = await users.UpdateAsync(user);
        return result.Succeeded ? ServiceResult.Success()
            : ServiceResult.Failure(string.Join("; ", result.Errors.Select(error => error.Description)));
    }

    private async Task<ApplicationUser> RequireUserAsync() =>
        await users.FindByIdAsync(currentUser.GetRequiredUserId())
        ?? throw new NotFoundException("Your account was not found.");
}
