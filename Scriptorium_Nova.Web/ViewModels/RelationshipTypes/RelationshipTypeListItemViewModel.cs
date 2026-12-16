namespace Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

public class RelationshipTypeListItemViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? InverseName { get; set; }

    public IReadOnlyList<string> SourceEntryTypeNames { get; set; } = [];

    public IReadOnlyList<string> TargetEntryTypeNames { get; set; } = [];

    public int RelationshipsCount { get; set; }
}
