using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class EntryMediaService : IEntryMediaService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;
    private readonly IEntryMediaStorage storage;

    public EntryMediaService(
        ApplicationDbContext context,
        ICurrentUserService currentUser,
        IWorldAccessService worldAccess,
        IEntryMediaStorage storage)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
        this.storage = storage;
    }

    public async Task<IReadOnlyList<EntryMediaViewModel>> GetForEntryAsync(int worldId, int entryId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);
        await RequireEntryAsync(worldId, entryId);

        return await context.EntryMedia
            .AsNoTracking()
            .Where(media => media.WorldId == worldId && media.EntryId == entryId)
            .OrderByDescending(media => media.IsCover)
            .ThenByDescending(media => media.CreatedOn)
            .ThenBy(media => media.Id)
            .Select(media => new EntryMediaViewModel
            {
                Id = media.Id,
                OriginalFileName = media.OriginalFileName,
                ContentType = media.ContentType,
                SizeBytes = media.SizeBytes,
                Width = media.Width,
                Height = media.Height,
                IsCover = media.IsCover
            })
            .ToListAsync();
    }

    public async Task<int> UploadAsync(int worldId, int entryId, IFormFile file)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        Entry entry = await RequireEntryAsync(worldId, entryId);

        if (file == null)
        {
            throw new InvalidEntryMediaException("Please select an image to upload.");
        }

        bool anyCover = await context.EntryMedia
            .AsNoTracking()
            .AnyAsync(media => media.WorldId == worldId && media.EntryId == entryId && media.IsCover);

        EntryMediaStoredFileViewModel stored = await storage.StoreAsync(worldId, entry.Id, file);
        string originalFileName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            originalFileName = "image";
        }

        if (originalFileName.Length > EntityValidation.EntryMedia.OriginalFileNameMaxLength)
        {
            originalFileName = originalFileName[..EntityValidation.EntryMedia.OriginalFileNameMaxLength];
        }

        EntryMedia media = new()
        {
            EntryId = entry.Id,
            WorldId = worldId,
            UploadedById = currentUser.GetRequiredUserId(),
            OriginalFileName = originalFileName,
            StoredFileName = stored.StoredFileName,
            ThumbnailFileName = stored.ThumbnailFileName,
            ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes,
            Width = stored.Width,
            Height = stored.Height,
            ThumbnailWidth = stored.ThumbnailWidth,
            ThumbnailHeight = stored.ThumbnailHeight,
            IsCover = !anyCover
        };

        await context.EntryMedia.AddAsync(media);
        await context.SaveChangesAsync();
        return media.Id;
    }

    public async Task<bool> SetCoverAsync(int worldId, int entryId, int mediaId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        await RequireEntryAsync(worldId, entryId);

        EntryMedia? media = await context.EntryMedia
            .FirstOrDefaultAsync(candidate => candidate.WorldId == worldId
                && candidate.EntryId == entryId && candidate.Id == mediaId);
        if (media == null)
        {
            return false;
        }

        List<EntryMedia> existingCovers = await context.EntryMedia
            .Where(candidate => candidate.WorldId == worldId
                && candidate.EntryId == entryId && candidate.IsCover)
            .ToListAsync();
        foreach (EntryMedia cover in existingCovers)
        {
            cover.IsCover = false;
        }

        media.IsCover = true;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int worldId, int entryId, int mediaId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        await RequireEntryAsync(worldId, entryId);

        EntryMedia? media = await context.EntryMedia
            .FirstOrDefaultAsync(candidate => candidate.WorldId == worldId
                && candidate.EntryId == entryId && candidate.Id == mediaId);
        if (media == null)
        {
            return false;
        }

        bool wasCover = media.IsCover;
        context.EntryMedia.Remove(media);
        await context.SaveChangesAsync();

        await storage.DeleteAsync(worldId, entryId, media.StoredFileName);
        await storage.DeleteAsync(worldId, entryId, media.ThumbnailFileName);

        if (wasCover)
        {
            EntryMedia? replacement = await context.EntryMedia
                .Where(candidate => candidate.WorldId == worldId && candidate.EntryId == entryId)
                .OrderByDescending(candidate => candidate.CreatedOn)
                .ThenBy(candidate => candidate.Id)
                .FirstOrDefaultAsync();
            if (replacement != null)
            {
                replacement.IsCover = true;
                await context.SaveChangesAsync();
            }
        }

        return true;
    }

    public async Task<EntryMediaFileViewModel?> GetFileAsync(int worldId, int entryId, int mediaId, bool thumbnail)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);
        await RequireEntryAsync(worldId, entryId);

        EntryMedia? media = await context.EntryMedia
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.WorldId == worldId
                && candidate.EntryId == entryId && candidate.Id == mediaId);
        if (media == null)
        {
            return null;
        }

        string fileName = thumbnail ? media.ThumbnailFileName : media.StoredFileName;
        return await storage.ReadAsync(worldId, entryId, fileName, media.ContentType, media.OriginalFileName);
    }

    private async Task<Entry> RequireEntryAsync(int worldId, int entryId)
    {
        Entry? entry = await context.Entries
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == entryId && candidate.WorldId == worldId);
        if (entry == null)
        {
            throw new NotFoundException("Entry was not found.");
        }

        return entry;
    }
}
