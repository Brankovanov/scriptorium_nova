using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Attributes;

namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public class EntryTypeFormViewModel
{
    public int Id { get; set; }
    public int WorldId { get; set; }
    public string WorldName { get; set; } = null!;

    [Required(ErrorMessage = "Please enter a name.")]
    [StringLength(EntityValidation.EntryType.NameMaxLength,
        MinimumLength = EntityValidation.EntryType.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    [MustContainLetter]
    public string Name { get; set; } = null!;

    [StringLength(EntityValidation.EntryType.DescriptionMaxLength,
        ErrorMessage = "Description cannot exceed {1} characters.")]
    public string? Description { get; set; }
}
