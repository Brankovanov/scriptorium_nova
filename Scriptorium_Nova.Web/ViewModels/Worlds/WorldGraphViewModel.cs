namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public sealed class WorldGraphViewModel
{
    public IReadOnlyList<WorldGraphNodeViewModel> Nodes { get; set; } = [];

    public IReadOnlyList<WorldGraphEdgeViewModel> Edges { get; set; } = [];
}

public sealed class WorldGraphNodeViewModel
{
    public int Id { get; set; }

    public string Label { get; set; } = null!;

    public string EntryType { get; set; } = null!;
}

public sealed class WorldGraphEdgeViewModel
{
    public int Source { get; set; }

    public int Target { get; set; }

    public string Label { get; set; } = null!;
}
