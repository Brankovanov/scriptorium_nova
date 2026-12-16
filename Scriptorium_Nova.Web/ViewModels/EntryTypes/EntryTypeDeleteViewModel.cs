namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public class EntryTypeDeleteViewModel
{
    public int Id { get; set; }
    public int WorldId { get; set; }
    public string WorldName { get; set; } = null!;
    public string Name { get; set; } = null!;
    public int EntriesCount { get; set; }
    public int RelationshipTypesCount { get; set; }
}
