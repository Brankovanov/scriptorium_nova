namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicRelationshipDto
{
    public int SourceEntryId { get; set; }

    public string SourceEntryName { get; set; } = null!;

    public int TargetEntryId { get; set; }

    public string TargetEntryName { get; set; } = null!;

    public string TypeName { get; set; } = null!;

    public string? InverseName { get; set; }
}
