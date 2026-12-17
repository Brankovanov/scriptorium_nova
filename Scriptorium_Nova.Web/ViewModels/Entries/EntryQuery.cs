using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryQuery
{
	public string? SearchTerm { get; set; }

	public string? Tag { get; set; }

	public EntryStatus? Status { get; set; }

	public int? EntryTypeId { get; set; }

	public int? WorldId { get; set; }

	public bool AllWorlds { get; set; }

	public EntrySortOrder Sort { get; set; } = EntrySortOrder.Name;

	public int Page { get; set; } = 1;

	// Bound from the URL as well, so the service clamps it to a safe range.
	public int PageSize { get; set; } = Paging.DefaultPageSize;
}
