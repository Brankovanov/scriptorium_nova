namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicEntryDto : PublicEntrySummaryDto
{
    public IReadOnlyList<PublicEntryMediaDto> Media { get; set; } = [];

    public string? RenderedDetails { get; set; }

    public IReadOnlyList<PublicRelationshipDto> Relationships { get; set; } = [];
}
