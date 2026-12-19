namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public sealed class WorldTimelineViewModel
{
    public int WorldId { get; set; }

    public IReadOnlyList<WorldTimelineEntryViewModel> Entries { get; set; } = [];
}

public sealed class WorldTimelineEntryViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public int? Era { get; set; }

    public int? Year { get; set; }

    public int? Month { get; set; }

    public int? Day { get; set; }
}
