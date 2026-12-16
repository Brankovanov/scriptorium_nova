using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryListItemViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Summary { get; set; } = null!;

    public string EntryTypeName { get; set; } = null!;

    public EntryStatus Status { get; set; } = EntryStatus.Draft;

    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public IReadOnlyList<string> Tags { get; set; } = [];

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public DateTime CreatedOn { get; set; }
}