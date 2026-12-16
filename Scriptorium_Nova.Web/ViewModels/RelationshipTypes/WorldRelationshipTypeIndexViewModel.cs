namespace Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

public class WorldRelationshipTypeIndexViewModel
{
    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public IReadOnlyList<RelationshipTypeListItemViewModel> RelationshipTypes { get; set; } = [];
}
