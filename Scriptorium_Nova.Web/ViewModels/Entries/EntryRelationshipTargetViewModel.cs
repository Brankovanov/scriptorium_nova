namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryRelationshipTargetViewModel
{
    public int Id { get; set; }

    public int EntryTypeId { get; set; }

    public string Name { get; set; } = null!;

    public string EntryTypeName { get; set; } = null!;
}
