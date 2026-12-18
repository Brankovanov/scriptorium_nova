using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Attributes;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public class WorldFormViewModel
{
    public int Id { get; set; }

    public string? Slug { get; set; }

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

    [EnumDataType(typeof(WorldVisibility))]
    [Display(Name = "Visibility")]
    public WorldVisibility Visibility { get; set; } = WorldVisibility.Private;

    [StringLength(EntityValidation.World.AllowedOriginsMaxLength)]
    [WorldOrigins]
    [Display(Name = "Allowed API origins")]
    public string? AllowedOriginsInput { get; set; }

    public string? ShareToken { get; set; }
}