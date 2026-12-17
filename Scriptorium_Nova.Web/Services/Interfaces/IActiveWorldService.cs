using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IActiveWorldService
{
    Task<ActiveWorldSelectionViewModel> GetSelectionAsync();

    Task<int?> GetActiveWorldIdAsync();

    Task SetActiveWorldAsync(int? worldId);
}
