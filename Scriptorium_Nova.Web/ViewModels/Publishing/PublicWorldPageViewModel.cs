using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicWorldPageViewModel
{
    public PublicWorldDetailsDto World { get; set; } = null!;

    public PagedResult<PublicEntrySummaryDto> Entries { get; set; } = new();

    public PublicEntryQuery Query { get; set; } = new();

    public string? ShareToken { get; set; }
}
