using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public class PublicWorldDetailsDto
{
    public string Slug { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public WorldVisibility Visibility { get; set; }

    public IReadOnlyList<string> EntryTypes { get; set; } = [];

    public IReadOnlyList<PublicTagDto> Tags { get; set; } = [];
}
