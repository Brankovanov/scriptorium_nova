using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.WorldMembers;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldMembershipService
{
    Task<WorldMembersViewModel> GetMembersAsync(int worldId);
    Task<List<WorldInvitationItem>> GetMyInvitationsAsync();
    Task<ServiceResult> InviteAsync(int worldId, string email, WorldRole role);
    Task<ServiceResult> ChangeRoleAsync(int worldId, string userId, WorldRole role);
    Task<ServiceResult> RemoveMemberAsync(int worldId, string userId);
    Task<ServiceResult> TransferOwnershipAsync(int worldId, string userId);
    Task<ServiceResult> RevokeAsync(int worldId, int invitationId);
    Task<ServiceResult> RespondAsync(int invitationId, bool accept);
}
