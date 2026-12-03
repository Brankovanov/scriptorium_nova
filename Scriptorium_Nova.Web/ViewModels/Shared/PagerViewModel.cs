using System.Globalization;

namespace Scriptorium_Nova.Web.ViewModels.Shared;

public class PagerViewModel
{
	public int Page { get; init; }

	public int TotalPages { get; init; }

	public string Controller { get; init; } = null!;

	public string Action { get; init; } = "Index";

	// Active filters that must survive a page change (search, type, sort).
	public IReadOnlyDictionary<string, string> RouteValues { get; init; } = new Dictionary<string, string>();

	public Dictionary<string, string> RouteDataFor(int page)
	{
		return new Dictionary<string, string>(RouteValues)
		{
			["page"] = page.ToString(CultureInfo.InvariantCulture)
		};
	}

	// Returns page numbers; null stands for an ellipsis.
	public IEnumerable<int?> PageNumbers(int radius = 2)
	{
		int start = Math.Max(1, Page - radius);
		int end = Math.Min(TotalPages, Page + radius);

		if (start > 1)
		{
			yield return 1;

			if (start > 2)
			{
				yield return null;
			}
		}

		for (int number = start; number <= end; number++)
		{
			yield return number;
		}

		if (end < TotalPages)
		{
			if (end < TotalPages - 1)
			{
				yield return null;
			}

			yield return TotalPages;
		}
	}
}