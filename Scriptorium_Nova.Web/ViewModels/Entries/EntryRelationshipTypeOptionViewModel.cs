namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryRelationshipTypeOptionViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public IReadOnlyList<EntryRelationshipTargetViewModel> Targets { get; set; } = [];
}
