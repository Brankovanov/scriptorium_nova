using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.Notifications;

public sealed record NotificationViewModel(long Id, NotificationKind Kind, int? EntryId, DateTime CreatedOn, bool IsRead);
