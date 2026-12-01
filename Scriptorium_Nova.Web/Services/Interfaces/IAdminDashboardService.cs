using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IAdminDashboardService
{
	Task<AdminDashboardViewModel> GetSummaryAsync();
}