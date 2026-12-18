namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicEntrySummaryDto
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Summary { get; set; } = null!;

    public string TypeName { get; set; } = null!;

    public IReadOnlyList<string> Tags { get; set; } = [];
}
