using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldStructureService
{
    Task<WorldGraphViewModel> GetGraphAsync(int worldId, int? entryId = null);

    Task<WorldConsistencyViewModel> GetConsistencyReportAsync(int worldId);
}
