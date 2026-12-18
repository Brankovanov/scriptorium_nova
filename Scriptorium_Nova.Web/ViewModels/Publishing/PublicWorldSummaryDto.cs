namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicWorldSummaryDto
{
    public string Slug { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public int EntryCount { get; set; }
}
