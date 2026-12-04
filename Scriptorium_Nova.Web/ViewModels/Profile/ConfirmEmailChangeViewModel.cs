using System.ComponentModel.DataAnnotations;

namespace Scriptorium_Nova.Web.ViewModels.Profile;

public class ConfirmEmailChangeViewModel
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(4096)]
    public string Code { get; set; } = string.Empty;
}
