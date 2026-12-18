using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class CoordinatedAdminWorldService : IAdminWorldService
{
    private readonly AdminWorldService worlds;
    private readonly IWorldConnectionCoordinator connections;

    public CoordinatedAdminWorldService(AdminWorldService worlds, IWorldConnectionCoordinator connections)
    {
        this.worlds = worlds;
        this.connections = connections;
    }

    public Task<IEnumerable<AdminWorldListItemViewModel>> GetAllAsync() => worlds.GetAllAsync();
    public Task<AdminWorldDeleteViewModel> GetForDeleteAsync(int id) => worlds.GetForDeleteAsync(id);

    public Task<ServiceResult> DeleteAsync(int id) => connections.SynchronizeAsync(
        () => worlds.DeleteWithEvictionAsync(id, () => connections.RemoveWorldAsync(id)));
}
