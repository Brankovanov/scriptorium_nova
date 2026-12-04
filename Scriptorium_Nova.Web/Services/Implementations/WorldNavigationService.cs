using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class WorldNavigationService : IWorldNavigationService
{
    private readonly IWorldService worldService;
    private Task<IReadOnlyList<WorldListItemViewModel>>? worldsTask;

    public WorldNavigationService(IWorldService worldService)
    {
        this.worldService = worldService;
    }

    public Task<IReadOnlyList<WorldListItemViewModel>> GetWorldsAsync() =>
        worldsTask ??= LoadWorldsAsync();

    private async Task<IReadOnlyList<WorldListItemViewModel>> LoadWorldsAsync() =>
        (await worldService.GetMineAsync()).ToList();
}
