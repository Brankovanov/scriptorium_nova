namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public class WorldEntryTypeIndexViewModel
{
    public int WorldId { get; set; }
    public string WorldName { get; set; } = null!;
    public IEnumerable<EntryTypeListItemViewModel> EntryTypes { get; set; } = new List<EntryTypeListItemViewModel>();
}
