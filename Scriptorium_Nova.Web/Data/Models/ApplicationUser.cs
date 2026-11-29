using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(
        EntityValidation.User.DisplayNameMaxLength,
        MinimumLength = EntityValidation.User.DisplayNameMinLength,
        ErrorMessage = "Display name must be between {2} and {1} characters.")]
    public string DisplayName { get; set; } = null!;
}