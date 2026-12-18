using System.Data;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Notes;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class NoteService : INoteService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;

    public NoteService(ApplicationDbContext context, ICurrentUserService currentUser)
    {
        this.context = context;
        this.currentUser = currentUser;
    }

    public async Task<bool> EntryExistsAsync(int entryId)
    {
        string? userId = currentUser.UserId;
        return !string.IsNullOrEmpty(userId) && await context.Entries.AnyAsync(e =>
            e.Id == entryId && context.WorldMembers.Any(m => m.WorldId == e.WorldId && m.UserId == userId));
    }

    public async Task<int> CountByEntryAsync(int entryId)
    {
        string? userId = currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return 0;
        }

        return await context.Notes.CountAsync(n => n.EntryId == entryId &&
            context.WorldMembers.Any(m => m.WorldId == n.Entry.WorldId && m.UserId == userId));
    }

    public async Task AddAsync(NoteFormViewModel model)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        Entry? entry = await GetWritableEntries().FirstOrDefaultAsync(e => e.Id == model.EntryId);
        if (entry == null)
        {
            throw new NotFoundException($"Entry {model.EntryId} not found.");
        }

        int noteCount = await context.Notes.CountAsync(n => n.EntryId == model.EntryId);
        if (noteCount >= EntityValidation.Note.MaxNotesPerEntry)
        {
            throw new NoteLimitExceededException(EntityValidation.Note.MaxNotesPerEntry);
        }

        Note note = new Note
        {
            Title = model.Title.Trim(),
            Text = model.Text.Trim(),
            EntryId = model.EntryId,
            AuthorId = currentUser.GetRequiredUserId()
        };

        await context.Notes.AddAsync(note);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<int?> DeleteAsync(int id)
    {
        string? userId = currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        Note? note = await context.Notes.Include(n => n.Entry).FirstOrDefaultAsync(n => n.Id == id &&
            context.WorldMembers.Any(m => m.WorldId == n.Entry.WorldId &&
                m.UserId == userId && m.Role >= WorldRole.Author));

        if (note == null)
        {
            return null;
        }

        int entryId = note.EntryId;

        context.Notes.Remove(note);
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = note.Entry.WorldId,
            ActorId = userId,
            SubjectUserId = note.AuthorId,
            Action = "note.deleted",
            Detail = $"Note ID: {note.Id}; Entry ID: {entryId}"
        });
        await context.SaveChangesAsync();

        return entryId;
    }

    private IQueryable<Entry> GetWritableEntries()
    {
        string? userId = currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
        {
            return context.Entries.Where(_ => false);
        }

        return context.Entries.Where(entry => context.WorldMembers.Any(member =>
            member.WorldId == entry.WorldId && member.UserId == userId && member.Role >= WorldRole.Author));
    }
}
