using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class World : AuditableEntity
{
    public World()
    {
        Members = new HashSet<WorldMember>();
        Entries = new HashSet<Entry>();
        EntryTypes = new HashSet<EntryType>();
        RelationshipTypes = new HashSet<RelationshipType>();
        Tags = new HashSet<Tag>();
    }

    [Key]
    public int Id { get; set; }

    public DateTime? DeletedOn { get; set; }

    [Required]
    [StringLength(
        EntityValidation.World.NameMaxLength,
        MinimumLength = EntityValidation.World.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    public string Name { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.World.SlugMaxLength)]
    public string Slug { get; set; } = null!;

    public WorldVisibility Visibility { get; set; } = WorldVisibility.Private;

    [StringLength(EntityValidation.World.ShareTokenMaxLength)]
    public string? ShareToken { get; set; }

    [StringLength(EntityValidation.World.AllowedOriginsMaxLength)]
    public string? AllowedOrigins { get; set; }

    [StringLength(
        EntityValidation.World.DescriptionMaxLength,
        ErrorMessage = "Description cannot exceed {1} characters.")]
    public string? Description { get; set; }

    [Required]
    public string OwnerId { get; set; } = null!;

    public virtual ApplicationUser Owner { get; set; } = null!;

    public virtual ICollection<WorldMember> Members { get; set; }

    public virtual ICollection<Entry> Entries { get; set; }

    public virtual ICollection<EntryType> EntryTypes { get; set; }

    public virtual ICollection<RelationshipType> RelationshipTypes { get; set; }

    public virtual ICollection<Tag> Tags { get; set; }
}