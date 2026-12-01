using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class AdminUserService : AdminServiceBase, IAdminUserService
{
	private readonly ApplicationDbContext context;
	private readonly UserManager<ApplicationUser> userManager;

	public AdminUserService(
		ApplicationDbContext context,
		UserManager<ApplicationUser> userManager,
		ICurrentUserService currentUser)
		: base(currentUser)
	{
		this.context = context;
		this.userManager = userManager;
	}

	public async Task<IEnumerable<AdminUserListItemViewModel>> GetUsersAsync()
	{
		EnsureAdministrator();
		string currentUserId = CurrentUserId;

		var users = await context.Users
			.AsNoTracking()
			.OrderBy(u => u.DisplayName)
			.Select(u => new
			{
				u.Id,
				u.DisplayName,
				u.Email,
				u.LockoutEnd,
				WorldsCount = context.WorldMembers.Count(m => m.UserId == u.Id)
			})
			.ToListAsync();

		List<string> administratorIds = await (
			from userRole in context.UserRoles
			join role in context.Roles on userRole.RoleId equals role.Id
			where role.Name == RoleNames.Administrator
			select userRole.UserId).ToListAsync();

		HashSet<string> administrators = administratorIds.ToHashSet();
		DateTimeOffset now = DateTimeOffset.UtcNow;

		return users
			.Select(u => new AdminUserListItemViewModel
			{
				Id = u.Id,
				DisplayName = u.DisplayName,
				Email = u.Email,
				WorldsCount = u.WorldsCount,
				IsAdministrator = administrators.Contains(u.Id),
				IsLocked = u.LockoutEnd.HasValue && u.LockoutEnd.Value > now,
				IsCurrentUser = u.Id == currentUserId
			})
			.ToList();
	}

	public async Task<ServiceResult> LockAsync(string userId)
	{
		EnsureAdministrator();

		if (userId == CurrentUserId)
		{
			return ServiceResult.Failure("You cannot lock your own account.");
		}

		ApplicationUser user = await GetUserAsync(userId);

		IdentityResult enabled = await userManager.SetLockoutEnabledAsync(user, true);
		if (!enabled.Succeeded)
		{
			return FromIdentity(enabled);
		}

		IdentityResult locked = await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
		if (!locked.Succeeded)
		{
			return FromIdentity(locked);
		}

		// Invalidates the user's existing sign-in cookie at its next validation.
		return FromIdentity(await userManager.UpdateSecurityStampAsync(user));
	}

	public async Task<ServiceResult> UnlockAsync(string userId)
	{
		EnsureAdministrator();

		ApplicationUser user = await GetUserAsync(userId);

		IdentityResult unlocked = await userManager.SetLockoutEndDateAsync(user, null);
		if (!unlocked.Succeeded)
		{
			return FromIdentity(unlocked);
		}

		return FromIdentity(await userManager.ResetAccessFailedCountAsync(user));
	}

	public async Task<ServiceResult> SetAdministratorAsync(string userId, bool isAdministrator)
	{
		EnsureAdministrator();

		ApplicationUser user = await GetUserAsync(userId);
		bool alreadyAdministrator = await userManager.IsInRoleAsync(user, RoleNames.Administrator);

		if (isAdministrator == alreadyAdministrator)
		{
			return ServiceResult.Success();
		}

		if (!isAdministrator && user.Id == CurrentUserId)
		{
			return ServiceResult.Failure("You cannot remove your own Administrator role.");
		}

		IdentityResult changed = isAdministrator
			? await userManager.AddToRoleAsync(user, RoleNames.Administrator)
			: await userManager.RemoveFromRoleAsync(user, RoleNames.Administrator);

		if (!changed.Succeeded)
		{
			return FromIdentity(changed);
		}

		return FromIdentity(await userManager.UpdateSecurityStampAsync(user));
	}

	private async Task<ApplicationUser> GetUserAsync(string userId) =>
		await userManager.FindByIdAsync(userId)
		?? throw new NotFoundException($"User {userId} was not found.");

	private static ServiceResult FromIdentity(IdentityResult result) =>
		result.Succeeded
			? ServiceResult.Success()
			: ServiceResult.Failure(string.Join(" ", result.Errors.Select(e => e.Description)));
}