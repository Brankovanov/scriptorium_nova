using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Profile/Email")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ProfileEmailController : Controller
{
    private readonly IProfileEmailService emailService;
    private readonly IProfileService profile;
    private readonly SignInManager<ApplicationUser> signIn;

    public ProfileEmailController(IProfileEmailService emailService, IProfileService profile, SignInManager<ApplicationUser> signIn)
    {
        this.emailService = emailService;
        this.profile = profile;
        this.signIn = signIn;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        await profile.GetAsync();
        if (!emailService.IsAvailable) return Unavailable();
        return View(new ChangeEmailViewModel());
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("email-change")]
    public async Task<IActionResult> Index(ChangeEmailViewModel model)
    {
        await profile.GetAsync();
        if (!emailService.IsAvailable) return Unavailable();
        if (ModelState.IsValid)
        {
            ServiceResult result = await emailService.RequestChangeAsync(model.NewEmail, model.CurrentPassword);
            if (result.Succeeded)
            {
                TempData["Success"] = "Confirmation sent to your new email address. Your login email is unchanged until you confirm.";
                return RedirectToAction("Index", "Profile");
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        model.CurrentPassword = string.Empty;
        if (ModelState.TryGetValue(nameof(model.CurrentPassword), out var state))
        {
            state.RawValue = null;
            state.AttemptedValue = null;
        }
        return View(model);
    }

    [HttpGet("Confirm")]
    public async Task<IActionResult> Confirm([FromQuery] ConfirmEmailChangeViewModel model)
    {
        await profile.GetAsync();
        if (!emailService.IsAvailable) return Unavailable();
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return View(model);
    }

    [HttpPost("Confirm")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPost(ConfirmEmailChangeViewModel model)
    {
        await profile.GetAsync();
        if (!emailService.IsAvailable) return Unavailable();
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!ModelState.IsValid) return View("Confirm", model);
        ServiceResult result = await emailService.ConfirmChangeAsync(model.Email, model.Code);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("Confirm", model);
        }
        ApplicationUser user = await signIn.UserManager.GetUserAsync(User)
            ?? throw new NotFoundException("Your account was not found.");
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Your login email was changed and verified. Use the new email next time you sign in.";
        return RedirectToAction("Index", "Profile");
    }

    private IActionResult Unavailable()
    {
        TempData["Error"] = "Email changes are unavailable until email delivery is configured.";
        return RedirectToAction("Index", "Profile");
    }
}
