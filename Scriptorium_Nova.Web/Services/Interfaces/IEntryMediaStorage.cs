using Microsoft.AspNetCore.Http;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IEntryMediaStorage
{
    Task<EntryMediaStoredFileViewModel> StoreAsync(int worldId, int entryId, IFormFile file);

    Task<EntryMediaFileViewModel?> ReadAsync(int worldId, int entryId, string fileName, string contentType, string originalFileName);

    Task DeleteAsync(int worldId, int entryId, string fileName);
}

public sealed class EntryMediaStoredFileViewModel
{
    public string StoredFileName { get; set; } = null!;

    public string ThumbnailFileName { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public long SizeBytes { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int ThumbnailWidth { get; set; }

    public int ThumbnailHeight { get; set; }
}
