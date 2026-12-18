namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryRevisionCompareViewModel
{
    public int EntryId { get; set; }

    public string EntryName { get; set; } = null!;

    public EntryRevisionItemViewModel Revision { get; set; } = null!;

    public string CurrentName { get; set; } = null!;

    public string CurrentSummary { get; set; } = null!;

    public string? CurrentDetails { get; set; }

    public Data.Models.EntryStatus CurrentStatus { get; set; }
}
