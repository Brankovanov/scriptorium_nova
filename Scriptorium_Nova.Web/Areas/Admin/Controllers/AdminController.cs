using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Administrator)]
public abstract class AdminController : Controller
{
	protected IActionResult RedirectWithResult(
		ServiceResult result,
		string successMessage,
		string action = "Index")
	{
		if (result.Succeeded)
		{
			TempData["Success"] = successMessage;
		}
		else
		{
			TempData["Error"] = result.Error;
		}

		return RedirectToAction(action);
	}
}