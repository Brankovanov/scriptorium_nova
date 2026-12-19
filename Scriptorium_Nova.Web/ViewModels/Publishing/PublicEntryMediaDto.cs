namespace Scriptorium_Nova.Web.ViewModels.Publishing;

public sealed class PublicEntryMediaDto
{
    public int Id { get; set; }

    public bool IsCover { get; set; }
}

public sealed class PublicEntryMediaFileDto
{
    public byte[] Bytes { get; set; } = [];

    public string ContentType { get; set; } = null!;

    public string OriginalFileName { get; set; } = null!;
}
