using Scriptorium_Nova.Web.ViewModels.Notifications;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationViewModel>> GetMineAsync();
    Task<bool> MarkReadAsync(long id);
}
