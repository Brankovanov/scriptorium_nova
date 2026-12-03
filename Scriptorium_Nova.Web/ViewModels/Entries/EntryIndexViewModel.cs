using System.Globalization;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryIndexViewModel
{
    public PagedResult<EntryListItemViewModel> Entries { get; set; } = new();

    public IEnumerable<EntryTypeSelectViewModel> EntryTypes { get; set; } = new List<EntryTypeSelectViewModel>();

    public string? SearchTerm { get; set; }

    public int? EntryTypeId { get; set; }

    public EntrySortOrder Sort { get; set; } = EntrySortOrder.Name;

    // Only the filters that are actually in use, so page links stay short.
    public IReadOnlyDictionary<string, string> PagerRouteValues()
    {
        Dictionary<string, string> values = new();

        if (!string.IsNullOrWhiteSpace(SearchTerm))
        {
            values["searchTerm"] = SearchTerm.Trim();
        }

        if (EntryTypeId.HasValue)
        {
            values["entryTypeId"] = EntryTypeId.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (Sort != EntrySortOrder.Name)
        {
            values["sort"] = Sort.ToString();
        }

        return values;
    }
}