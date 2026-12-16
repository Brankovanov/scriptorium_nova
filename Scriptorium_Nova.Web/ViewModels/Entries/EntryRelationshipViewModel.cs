namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryRelationshipViewModel
{
    public int RelationshipId { get; set; }

    public int RelatedEntryId { get; set; }

    public string RelatedEntryName { get; set; } = null!;

    public string RelatedEntryTypeName { get; set; } = null!;

    public string RelationshipTypeName { get; set; } = null!;

    public bool IsOutgoing { get; set; }
}
