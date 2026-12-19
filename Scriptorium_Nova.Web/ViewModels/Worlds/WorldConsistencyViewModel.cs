namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public sealed class WorldConsistencyViewModel
{
    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public IReadOnlyList<ConsistencyIssueViewModel> Issues { get; set; } = [];
}

public sealed class ConsistencyIssueViewModel
{
    public string Category { get; set; } = null!;

    public string Message { get; set; } = null!;

    public int? EntryId { get; set; }
}
