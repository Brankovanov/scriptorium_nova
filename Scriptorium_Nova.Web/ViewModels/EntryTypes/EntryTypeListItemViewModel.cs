namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public class EntryTypeListItemViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public int EntriesCount { get; set; }
}