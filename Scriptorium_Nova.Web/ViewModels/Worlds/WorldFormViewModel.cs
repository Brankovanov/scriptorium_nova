using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Attributes;

namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public class WorldFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Please enter a name.")]
    [StringLength(
        EntityValidation.World.NameMaxLength,
        MinimumLength = EntityValidation.World.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    [MustContainLetter]
    public string Name { get; set; } = null!;

    [StringLength(
        EntityValidation.World.DescriptionMaxLength,
        ErrorMessage = "Description cannot exceed {1} characters.")]
    public string? Description { get; set; }
}