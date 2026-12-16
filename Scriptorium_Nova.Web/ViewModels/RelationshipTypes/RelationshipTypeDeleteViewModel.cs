namespace Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

public class RelationshipTypeDeleteViewModel
{
    public int Id { get; set; }

    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public string Name { get; set; } = null!;

    public int RelationshipsCount { get; set; }
}
