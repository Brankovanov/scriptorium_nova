using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Profile")]
public class ProfileController : Controller
{
    private readonly IProfileService profile;
    private readonly SignInManager<ApplicationUser> signIn;
    private readonly IProfileEmailService emailService;

    public ProfileController(IProfileService profile, SignInManager<ApplicationUser> signIn, IProfileEmailService emailService)
    {
        this.profile = profile;
        this.signIn = signIn;
        this.emailService = emailService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        ProfileViewModel model = await profile.GetAsync();
        model.CanChangeEmail = emailService.IsAvailable;
        return View(model);
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        ProfileViewModel account = await profile.GetAsync();
        model.Email = account.Email;
        model.EmailConfirmed = account.EmailConfirmed;
        model.Roles = account.Roles;
        model.CanChangeEmail = emailService.IsAvailable;
        ModelState.Remove(nameof(model.Email));
        ModelState.Remove(nameof(model.EmailConfirmed));
        ModelState.Remove(nameof(model.Roles));
        ModelState.Remove(nameof(model.CanChangeEmail));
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

    [HttpGet("Password")]
    public async Task<IActionResult> ChangePassword()
    {
        await profile.GetAsync();
        return View(new ChangePasswordViewModel());
    }

    [HttpPost("Password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        await profile.GetAsync();
        if (!ModelState.IsValid)
        {
            return PasswordForm(model);
        }

        ServiceResult result = await profile.ChangePasswordAsync(model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return PasswordForm(model);
        }

        ApplicationUser user = await signIn.UserManager.GetUserAsync(User)
            ?? throw new NotFoundException("Your account was not found.");
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Your password was changed. Other sessions will need to sign in again.";
        return RedirectToAction(nameof(Index));
    }

    private ViewResult PasswordForm(ChangePasswordViewModel model)
    {
        model.CurrentPassword = string.Empty;
        model.NewPassword = string.Empty;
        model.ConfirmPassword = string.Empty;
        foreach (string field in new[] { nameof(model.CurrentPassword), nameof(model.NewPassword), nameof(model.ConfirmPassword) })
        {
            if (ModelState.TryGetValue(field, out var state))
            {
                state.RawValue = null;
                state.AttemptedValue = null;
            }
        }
        return View(model);
    }
}
