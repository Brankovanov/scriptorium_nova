using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Notifications;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class NotificationService : INotificationService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;

    public NotificationService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task<IReadOnlyList<NotificationViewModel>> GetMineAsync()
    {
        string userId = currentUser.GetRequiredUserId();
        return await context.Notifications.AsNoTracking()
            .Where(item => item.RecipientId == userId &&
                (item.Kind == NotificationKind.InvitationReceived ||
                 (context.WorldMembers.Any(member => member.WorldId == item.WorldId && member.UserId == userId) &&
                  (item.Kind != NotificationKind.CommentAdded ||
                   context.Entries.Any(entry => entry.Id == item.EntryId && entry.WorldId == item.WorldId)))))
            .OrderByDescending(item => item.Id).Take(200)
            .Select(item => new NotificationViewModel(item.Id, item.Kind, item.EntryId, item.CreatedOn, item.ReadOn != null))
            .ToListAsync();
    }

    public async Task<bool> MarkReadAsync(long id)
    {
        string userId = currentUser.GetRequiredUserId();
        Notification? item = await context.Notifications.SingleOrDefaultAsync(item => item.Id == id && item.RecipientId == userId);
        if (item == null) return false;
        item.ReadOn ??= DateTime.UtcNow;
        await context.SaveChangesAsync();
        return true;
    }
}
