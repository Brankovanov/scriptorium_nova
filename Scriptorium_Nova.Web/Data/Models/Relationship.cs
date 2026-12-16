using System.ComponentModel.DataAnnotations;

namespace Scriptorium_Nova.Web.Data.Models;

public class Relationship
{
    [Key]
    public int Id { get; set; }

    public int SourceEntryId { get; set; }

    public virtual Entry SourceEntry { get; set; } = null!;

    public int TargetEntryId { get; set; }

    public virtual Entry TargetEntry { get; set; } = null!;

    public int RelationshipTypeId { get; set; }

    public virtual RelationshipType RelationshipType { get; set; } = null!;

    public int WorldId { get; set; }

    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}
