using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IEntryTrashService
{
    Task<IReadOnlyList<TrashedEntryViewModel>> GetAsync(int worldId);
    Task<bool> RestoreAsync(int worldId, int entryId);
}
