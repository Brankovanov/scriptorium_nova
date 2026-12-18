using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class CoordinatedWorldService : IWorldService
{
    private readonly WorldService worlds;
    private readonly IWorldConnectionCoordinator connections;

    public CoordinatedWorldService(WorldService worlds, IWorldConnectionCoordinator connections)
    {
        this.worlds = worlds;
        this.connections = connections;
    }

    public Task<IEnumerable<WorldListItemViewModel>> GetMineAsync() => worlds.GetMineAsync();
    public Task<int> CreateAsync(WorldFormViewModel model) => worlds.CreateAsync(model);
    public Task<WorldDetailsViewModel> GetDetailsAsync(int worldId) => worlds.GetDetailsAsync(worldId);
    public Task<WorldFormViewModel> GetForEditAsync(int worldId) => worlds.GetForEditAsync(worldId);
    public Task EditAsync(int worldId, WorldFormViewModel model) => worlds.EditAsync(worldId, model);
    public Task<WorldDeleteViewModel> GetForDeleteAsync(int worldId) => worlds.GetForDeleteAsync(worldId);

    public Task DeleteAsync(int worldId) => connections.SynchronizeAsync(async () =>
    {
        await worlds.DeleteWithEvictionAsync(worldId, () => connections.RemoveWorldAsync(worldId));
        return true;
    });
}
