namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicEntryDto : PublicEntrySummaryDto
{
    public string? RenderedDetails { get; set; }

    public IReadOnlyList<PublicRelationshipDto> Relationships { get; set; } = [];
}
