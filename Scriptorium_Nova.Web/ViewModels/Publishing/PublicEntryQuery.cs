using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicEntryQuery
{
    public string? SearchTerm { get; set; }

    public string? Tag { get; set; }

    public string? Type { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = Paging.DefaultPageSize;
}
