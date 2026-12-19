namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicEntryDto : PublicEntrySummaryDto
{
    public int? TimelineEra { get; set; }

    public int? TimelineYear { get; set; }

    public int? TimelineMonth { get; set; }

    public int? TimelineDay { get; set; }

    public IReadOnlyList<PublicAttributeDto> Attributes { get; set; } = [];

    public IReadOnlyList<PublicEntryMediaDto> Media { get; set; } = [];

    public string? RenderedDetails { get; set; }

    public IReadOnlyList<PublicRelationshipDto> Relationships { get; set; } = [];
}
