namespace Scriptorium_Nova.Web.Data.Models;

public class RelationshipTypeTargetEntryType
{
    public int RelationshipTypeId { get; set; }

    public virtual RelationshipType RelationshipType { get; set; } = null!;

    public int EntryTypeId { get; set; }

    public virtual EntryType EntryType { get; set; } = null!;

    public int WorldId { get; set; }
}
