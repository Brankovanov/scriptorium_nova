using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Profile")]
public class ProfileController : Controller
{
    private readonly IProfileService profile;

    public ProfileController(IProfileService profile)
    {
        this.profile = profile;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await profile.GetAsync());

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        ProfileViewModel account = await profile.GetAsync();
        model.Email = account.Email;
        model.EmailConfirmed = account.EmailConfirmed;
        model.Roles = account.Roles;
        ModelState.Remove(nameof(model.Email));
        ModelState.Remove(nameof(model.EmailConfirmed));
        ModelState.Remove(nameof(model.Roles));
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        ServiceResult result = await profile.UpdateDisplayNameAsync(model.DisplayName);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(nameof(model.DisplayName), result.Error!);
            return View(model);
        }

        TempData["Success"] = "Your display name was updated.";
        return RedirectToAction(nameof(Index));
    }
}
