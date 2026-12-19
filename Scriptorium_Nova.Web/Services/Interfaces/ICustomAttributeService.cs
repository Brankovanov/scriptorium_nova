using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface ICustomAttributeService
{
    Task<IReadOnlyList<EntryAttributeInputViewModel>> GetInputsAsync(int entryTypeId, int worldId, int? entryId = null);

    Task<IReadOnlyList<EntryAttributeInputViewModel>> GetDisplayAsync(int entryId);

    Task<ServiceResult> SaveAsync(int entryId, int entryTypeId, int worldId, IReadOnlyList<EntryAttributeInputViewModel> inputs);

    Task<IReadOnlyList<AttributeDefinition>> GetDefinitionsAsync(int entryTypeId);

    Task<ServiceResult> CreateDefinitionAsync(int worldId, int entryTypeId, string name, AttributeDataType dataType, bool required, int order, string? choices);

    Task<ServiceResult> DeleteDefinitionAsync(int worldId, int entryTypeId, int definitionId);
}
