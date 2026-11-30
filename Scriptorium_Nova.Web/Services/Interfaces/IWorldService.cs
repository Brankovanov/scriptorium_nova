using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldService
{
    Task<IEnumerable<WorldListItemViewModel>> GetMineAsync();

    Task<int> CreateAsync(WorldFormViewModel model);

    Task<WorldDetailsViewModel> GetDetailsAsync(int worldId);

    Task<WorldFormViewModel> GetForEditAsync(int worldId);

    Task EditAsync(int worldId, WorldFormViewModel model);

    Task<WorldDeleteViewModel> GetForDeleteAsync(int worldId);

    Task DeleteAsync(int worldId);
}