using System.ComponentModel.DataAnnotations;

namespace Scriptorium_Nova.Web.ViewModels.Profile;

public class ChangeEmailViewModel
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    [Display(Name = "New login email")]
    public string NewEmail { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;
}
