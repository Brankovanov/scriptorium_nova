using Microsoft.AspNetCore.Identity;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> users;
    private readonly ICurrentUserService currentUser;
    private readonly ApplicationDbContext context;

    public ProfileService(UserManager<ApplicationUser> users, ICurrentUserService currentUser, ApplicationDbContext context)
    {
        this.users = users;
        this.currentUser = currentUser;
        this.context = context;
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

    public async Task<ServiceResult> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        ApplicationUser user = await RequireUserAsync();
        if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword) || newPassword.Length > 100)
        {
            return ServiceResult.Failure("Enter your current password and a new password of at most 100 characters.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        IdentityResult result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
            return ServiceResult.Failure(string.Join("; ", result.Errors.Select(error => error.Description)));

        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            ActorId = user.Id,
            SubjectUserId = user.Id,
            Action = "account.password_changed"
        });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    private async Task<ApplicationUser> RequireUserAsync() =>
        await users.FindByIdAsync(currentUser.GetRequiredUserId())
        ?? throw new NotFoundException("Your account was not found.");
}
