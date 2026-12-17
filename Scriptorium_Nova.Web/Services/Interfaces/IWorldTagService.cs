using Scriptorium_Nova.Web.ViewModels.Tags;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldTagService
{
    Task<WorldTagIndexViewModel> GetAllAsync(int worldId);
}
