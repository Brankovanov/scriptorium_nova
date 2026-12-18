namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryRevisionHistoryViewModel
{
    public int EntryId { get; set; }

    public string EntryName { get; set; } = null!;

    public IReadOnlyList<EntryRevisionItemViewModel> Revisions { get; set; } = [];
}

public class EntryRevisionItemViewModel
{
    public int Id { get; set; }

    public DateTime RecordedOn { get; set; }

    public string? AuthorName { get; set; }

    public string? ChangeNote { get; set; }

    public bool IsBaseline { get; set; }

    public string Name { get; set; } = null!;

    public string Summary { get; set; } = null!;

    public string? Details { get; set; }

    public Data.Models.EntryStatus Status { get; set; }
}
