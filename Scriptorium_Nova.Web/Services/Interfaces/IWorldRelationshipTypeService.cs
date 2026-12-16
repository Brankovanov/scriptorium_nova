using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.RelationshipTypes;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldRelationshipTypeService
{
    Task<WorldRelationshipTypeIndexViewModel> GetAllAsync(int worldId);

    Task<RelationshipTypeFormViewModel> GetForCreateAsync(int worldId);

    Task<RelationshipTypeFormViewModel> GetForEditAsync(int worldId, int id);

    Task<ServiceResult> CreateAsync(int worldId, RelationshipTypeFormViewModel model);

    Task<ServiceResult> EditAsync(int worldId, int id, RelationshipTypeFormViewModel model);

    Task<RelationshipTypeDeleteViewModel> GetForDeleteAsync(int worldId, int id);

    Task<ServiceResult> DeleteAsync(int worldId, int id);
}
