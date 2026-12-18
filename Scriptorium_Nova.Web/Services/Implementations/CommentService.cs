using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Comments;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class CommentService : ICommentService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;

    public CommentService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task AddAsync(CommentFormViewModel model)
    {
        string? userId = currentUser.UserId;
        int? worldId = string.IsNullOrEmpty(userId) ? null : await context.Entries
            .Where(entry => entry.Id == model.EntryId && context.WorldMembers.Any(member =>
                member.WorldId == entry.WorldId && member.UserId == userId))
            .Select(entry => (int?)entry.WorldId).SingleOrDefaultAsync();
        if (worldId == null)
        {
            throw new NotFoundException("Entry not found.");
        }

        string text = model.Text?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Length > EntityValidation.Comment.TextMaxLength)
        {
            throw new InvalidCommentException();
        }

        context.Comments.Add(new Comment
        {
            EntryId = model.EntryId,
            AuthorId = userId!,
            Text = text,
            CreatedOn = DateTime.UtcNow
        });
        List<string> recipients = await context.WorldMembers.Where(member => member.WorldId == worldId && member.UserId != userId)
            .Select(member => member.UserId).ToListAsync();
        context.Notifications.AddRange(recipients.Select(recipient => new Notification
        {
            RecipientId = recipient,
            WorldId = worldId.Value,
            EntryId = model.EntryId,
            Kind = NotificationKind.CommentAdded
        }));
        await context.SaveChangesAsync();
    }

    public async Task<int?> DeleteAsync(int id)
    {
        string? userId = currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        Comment? comment = await context.Comments.Include(candidate => candidate.Entry).FirstOrDefaultAsync(candidate => candidate.Id == id &&
            context.WorldMembers.Any(member => member.WorldId == candidate.Entry.WorldId &&
                member.UserId == userId && (member.Role == WorldRole.Owner || candidate.AuthorId == userId)));
        if (comment == null)
        {
            return null;
        }

        int entryId = comment.EntryId;
        context.Comments.Remove(comment);
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = comment.Entry.WorldId,
            ActorId = userId,
            SubjectUserId = comment.AuthorId,
            Action = "comment.deleted",
            Detail = $"Comment ID: {comment.Id}; Entry ID: {entryId}"
        });
        await context.SaveChangesAsync();
        return entryId;
    }
}
