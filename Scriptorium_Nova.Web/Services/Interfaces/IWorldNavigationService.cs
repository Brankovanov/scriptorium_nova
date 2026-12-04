using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldNavigationService
{
    Task<IReadOnlyList<WorldListItemViewModel>> GetWorldsAsync();
}
