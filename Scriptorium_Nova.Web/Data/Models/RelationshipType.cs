using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class RelationshipType
{
    private string name = null!;

    public RelationshipType()
    {
        Relationships = new HashSet<Relationship>();
        SourceEntryTypes = new HashSet<RelationshipTypeSourceEntryType>();
        TargetEntryTypes = new HashSet<RelationshipTypeTargetEntryType>();
    }

    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(
        EntityValidation.RelationshipType.NameMaxLength,
        MinimumLength = EntityValidation.RelationshipType.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    public string Name
    {
        get => this.name;
        set
        {
            this.name = value;
            NameNormalized = UniqueNameNormalizer.Normalize(value);
        }
    }

    [Required]
    [StringLength(EntityValidation.RelationshipType.NameMaxLength)]
    public string NameNormalized { get; set; } = null!;

    [StringLength(EntityValidation.RelationshipType.InverseNameMaxLength)]
    public string? InverseName { get; set; }

    public int WorldId { get; set; }

    public virtual World World { get; set; } = null!;

    public virtual ICollection<Relationship> Relationships { get; set; }

    public virtual ICollection<RelationshipTypeSourceEntryType> SourceEntryTypes { get; set; }

    public virtual ICollection<RelationshipTypeTargetEntryType> TargetEntryTypes { get; set; }
}
