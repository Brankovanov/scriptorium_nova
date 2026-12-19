namespace Scriptorium_Nova.Web.ViewModels.Entries;

public sealed class EntryMediaFileViewModel
{
    public byte[] Bytes { get; set; } = [];

    public string ContentType { get; set; } = null!;

    public string OriginalFileName { get; set; } = null!;
}
