using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class AdminDashboardService : AdminServiceBase, IAdminDashboardService
{
	private readonly ApplicationDbContext context;

	public AdminDashboardService(ApplicationDbContext context, ICurrentUserService currentUser)
		: base(currentUser)
	{
		this.context = context;
	}

	public async Task<AdminDashboardViewModel> GetSummaryAsync()
	{
		EnsureAdministrator();

		return new AdminDashboardViewModel
		{
			UsersCount = await context.Users.CountAsync(),
			WorldsCount = await context.Worlds.CountAsync(),
			EntriesCount = await context.Entries.CountAsync(),
			EntryTypesCount = await context.EntryTypes.CountAsync()
		};
	}
}