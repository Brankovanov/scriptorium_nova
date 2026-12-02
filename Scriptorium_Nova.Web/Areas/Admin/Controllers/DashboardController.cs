using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

public class DashboardController : AdminController
{
	private readonly IAdminDashboardService dashboardService;

	public DashboardController(IAdminDashboardService dashboardService)
	{
		this.dashboardService = dashboardService;
	}

	[HttpGet]
	public async Task<IActionResult> Index()
	{
		return View(await dashboardService.GetSummaryAsync());
	}
}