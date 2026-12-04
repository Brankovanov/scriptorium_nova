using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public class EntryTypeDetailsViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public IEnumerable<EntryListItemViewModel> Entries { get; set; } = new List<EntryListItemViewModel>();
}