using System.Globalization;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryIndexViewModel
{
    public PagedResult<EntryListItemViewModel> Entries { get; set; } = new();

    public IEnumerable<EntryTypeSelectViewModel> EntryTypes { get; set; } = new List<EntryTypeSelectViewModel>();

    public string? SearchTerm { get; set; }

    public string? Tag { get; set; }

    public EntryStatus? Status { get; set; }

    public int? EntryTypeId { get; set; }

    public int? WorldId { get; set; }

    public bool AllWorlds { get; set; }

    public IEnumerable<WorldListItemViewModel> Worlds { get; set; } = new List<WorldListItemViewModel>();

    public bool HasWritableWorld => Worlds.Any(world => world.Role >= WorldRole.Author);

    public bool CanCreateEntry => Worlds.Any(world => world.Role >= WorldRole.Author &&
        (!WorldId.HasValue || world.Id == WorldId.Value));

    public EntrySortOrder Sort { get; set; } = EntrySortOrder.Name;

    // Only the filters that are actually in use, so page links stay short.
    public IReadOnlyDictionary<string, string> PagerRouteValues()
    {
        Dictionary<string, string> values = new();

        if (!string.IsNullOrWhiteSpace(SearchTerm))
        {
            values["searchTerm"] = SearchTerm.Trim();
        }

        if (!string.IsNullOrWhiteSpace(Tag))
        {
            values["tag"] = Tag.Trim();
        }

        if (Status.HasValue)
        {
            values["status"] = Status.Value.ToString();
        }

        if (EntryTypeId.HasValue)
        {
            values["entryTypeId"] = EntryTypeId.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (WorldId.HasValue)
        {
            values["worldId"] = WorldId.Value.ToString(CultureInfo.InvariantCulture);
        }
        else if (AllWorlds)
        {
            values["allWorlds"] = "true";
        }

        if (Sort != EntrySortOrder.Name)
        {
            values["sort"] = Sort.ToString();
        }

        return values;
    }
}