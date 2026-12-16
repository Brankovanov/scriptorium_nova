using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

public class RelationshipTypeFormViewModel
{
    public int Id { get; set; }

    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    [Required(ErrorMessage = "Please enter a relationship name.")]
    [StringLength(
        EntityValidation.RelationshipType.NameMaxLength,
        MinimumLength = EntityValidation.RelationshipType.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    public string Name { get; set; } = null!;

    [StringLength(EntityValidation.RelationshipType.InverseNameMaxLength,
        ErrorMessage = "Inverse name cannot exceed {1} characters.")]
    public string? InverseName { get; set; }

    public List<int> SourceEntryTypeIds { get; set; } = [];

    public List<int> TargetEntryTypeIds { get; set; } = [];

    public IReadOnlyList<RelationshipEntryTypeOptionViewModel> EntryTypes { get; set; } = [];
}
