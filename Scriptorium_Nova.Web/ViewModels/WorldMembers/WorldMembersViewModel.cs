using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.WorldMembers;

public sealed class WorldMembersViewModel
{
    public int WorldId { get; set; }
    public string WorldName { get; set; } = string.Empty;
    public List<WorldMemberItem> Members { get; set; } = [];
    public List<WorldInvitationItem> Invitations { get; set; } = [];
    public InviteWorldMemberViewModel Invitation { get; set; } = new();
}

public sealed record WorldMemberItem(string UserId, string DisplayName, string? Email, WorldRole Role, bool IsOwner);
public sealed record WorldInvitationItem(int Id, int WorldId, string WorldName, string RecipientName, string? RecipientEmail, WorldRole Role);
public sealed record RemoveWorldMemberViewModel(int WorldId, string WorldName, string UserId, string DisplayName);
public sealed record TransferWorldOwnershipViewModel(int WorldId, string WorldName, string UserId, string DisplayName);

public sealed class InviteWorldMemberViewModel
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public WorldRole? Role { get; set; }
}
