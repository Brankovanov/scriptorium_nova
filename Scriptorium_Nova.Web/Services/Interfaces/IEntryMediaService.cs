using Microsoft.AspNetCore.Http;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IEntryMediaService
{
    Task<IReadOnlyList<EntryMediaViewModel>> GetForEntryAsync(int worldId, int entryId);

    Task<int> UploadAsync(int worldId, int entryId, IFormFile file);

    Task<bool> SetCoverAsync(int worldId, int entryId, int mediaId);

    Task<bool> DeleteAsync(int worldId, int entryId, int mediaId);

    Task<EntryMediaFileViewModel?> GetFileAsync(int worldId, int entryId, int mediaId, bool thumbnail);
}
