namespace Scriptorium_Nova.Web.ViewModels.Entries;

public sealed class EntryMediaViewModel
{
    public int Id { get; set; }

    public string OriginalFileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public long SizeBytes { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public bool IsCover { get; set; }
}
