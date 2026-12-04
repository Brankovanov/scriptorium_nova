using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Profile;

public class ProfileViewModel
{
    [Required]
    [StringLength(EntityValidation.User.DisplayNameMaxLength,
        MinimumLength = EntityValidation.User.DisplayNameMinLength,
        ErrorMessage = "Display name must be between {2} and {1} characters.")]
    [Display(Name = "Display name")]
    public string DisplayName { get; set; } = string.Empty;

    [BindNever]
    public string? Email { get; set; }

    [BindNever]
    public bool EmailConfirmed { get; set; }

    [BindNever]
    public IList<string> Roles { get; set; } = new List<string>();

    [BindNever]
    public bool CanChangeEmail { get; set; }
}
