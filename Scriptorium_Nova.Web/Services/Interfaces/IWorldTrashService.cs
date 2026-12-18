using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldTrashService
{
    Task<IReadOnlyList<TrashedWorldViewModel>> GetMineAsync();
    Task<bool> RestoreAsync(int worldId);
}
