using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IRelationshipService
{
    Task<IReadOnlyList<EntryRelationshipViewModel>> GetForEntryAsync(int entryId);

    Task<IReadOnlyList<EntryRelationshipTypeOptionViewModel>> GetAddOptionsAsync(int entryId);

    Task<int> AddAsync(int sourceEntryId, int targetEntryId, int relationshipTypeId);

    Task<bool> RemoveAsync(int relationshipId);
}
