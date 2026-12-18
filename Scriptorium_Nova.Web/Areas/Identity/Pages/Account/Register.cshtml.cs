using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;

namespace Scriptorium_Nova.Web.Areas.Identity.Pages.Account;

public class RegisterModel : PageModel
{
    private readonly UserManager<ApplicationUser> userManager;
    private readonly SignInManager<ApplicationUser> signInManager;
    private readonly ApplicationDbContext context;

    public RegisterModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context)
    {
        this.userManager = userManager;
        this.signInManager = signInManager;
        this.context = context;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using IDbContextTransaction transaction =
            await context.Database.BeginTransactionAsync();

        ApplicationUser user = new()
        {
            UserName = Input.Email,
            Email = Input.Email,
            DisplayName = Input.DisplayName.Trim()
        };

        IdentityResult created = await userManager.CreateAsync(user, Input.Password);

        if (!created.Succeeded)
        {
            AddErrors(created);
            return Page();
        }

        IdentityResult roleResult = await userManager.AddToRoleAsync(user, RoleNames.User);

        if (!roleResult.Succeeded)
        {
            // Never leave an account without its role.
            await userManager.DeleteAsync(user);
            await transaction.RollbackAsync();
            AddErrors(roleResult);
            return Page();
        }

        string worldName = $"{user.DisplayName}'s World";
        HashSet<string> existingSlugs = new(
            await context.Worlds.IgnoreQueryFilters().Select(world => world.Slug).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);
        World world = new()
        {
            Name = worldName,
            Slug = WorldSlug.CreateUnique(worldName, existingSlugs),
            OwnerId = user.Id,
            EntryTypes = DefaultEntryTypes.Create(),
            RelationshipTypes = DefaultRelationshipTypes.Create()
        };
        world.Members.Add(new WorldMember { UserId = user.Id, Role = WorldRole.Owner });
        context.Worlds.Add(world);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        await signInManager.SignInAsync(user, isPersistent: false);

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "~/");
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (IdentityError error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    public class InputModel
    {
        [Required]
        [StringLength(
            EntityValidation.User.DisplayNameMaxLength,
            MinimumLength = EntityValidation.User.DisplayNameMinLength,
            ErrorMessage = "Display name must be between {2} and {1} characters.")]
        [Display(Name = "Display name")]
        public string DisplayName { get; set; } = null!;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least {2} characters long.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = null!;

        [DataType(DataType.Password)]
        [Display(Name = "Confirm password")]
        [Compare(nameof(Password), ErrorMessage = "The password and confirmation do not match.")]
        public string ConfirmPassword { get; set; } = null!;
    }
}