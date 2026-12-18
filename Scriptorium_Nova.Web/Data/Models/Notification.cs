namespace Scriptorium_Nova.Web.Data.Models;

public sealed class Notification
{
    public long Id { get; set; }
    public string RecipientId { get; set; } = null!;
    public ApplicationUser Recipient { get; set; } = null!;
    public NotificationKind Kind { get; set; }
    public int WorldId { get; set; }
    public int? EntryId { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    public DateTime? ReadOn { get; set; }
}

public enum NotificationKind
{
    InvitationReceived = 1,
    InvitationAccepted = 2,
    InvitationDeclined = 3,
    CommentAdded = 4
}
