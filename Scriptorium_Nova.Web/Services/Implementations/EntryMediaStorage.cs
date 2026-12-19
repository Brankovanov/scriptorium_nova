using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using SkiaSharp;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class EntryMediaStorage : IEntryMediaStorage
{
    private readonly IWebHostEnvironment environment;

    public EntryMediaStorage(IWebHostEnvironment environment)
    {
        this.environment = environment;
    }

    public async Task<EntryMediaStoredFileViewModel> StoreAsync(int worldId, int entryId, IFormFile file)
    {
        if (file.Length <= 0)
            throw new InvalidEntryMediaException("The selected image is empty.");
        if (file.Length > EntityValidation.EntryMedia.MaxUploadBytes)
            throw new InvalidEntryMediaException("Images cannot exceed 10 MB.");

        await using MemoryStream source = new();
        await using (Stream input = file.OpenReadStream())
            await input.CopyToAsync(source);

        byte[] sourceBytes = source.ToArray();
        SKEncodedImageFormat? format = DetectFormat(sourceBytes);
        if (!format.HasValue)
            throw new InvalidEntryMediaException("The selected file is not a supported JPEG, PNG or WebP image.");

        using SKBitmap? bitmap = SKBitmap.Decode(sourceBytes);
        if (bitmap == null)
            throw new InvalidEntryMediaException("The selected image could not be decoded.");

        SKEncodedImageFormat encodedFormat = format.Value;
        string extension = encodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => ".jpg",
            SKEncodedImageFormat.Png => ".png",
            _ => ".webp"
        };
        string contentType = encodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Png => "image/png",
            _ => "image/webp"
        };

        string storedName = $"{Guid.NewGuid():N}{extension}";
        string thumbnailName = $"{Guid.NewGuid():N}{extension}";
        string directory = GetDirectory(worldId, entryId);
        Directory.CreateDirectory(directory);

        byte[] originalBytes = Encode(bitmap, encodedFormat);
        (int thumbnailWidth, int thumbnailHeight) = GetThumbnailSize(
            bitmap.Width, bitmap.Height,
            EntityValidation.EntryMedia.ThumbnailWidth,
            EntityValidation.EntryMedia.ThumbnailHeight);
        using SKBitmap thumbnail = bitmap.Resize(
            new SKImageInfo(thumbnailWidth, thumbnailHeight),
            SKFilterQuality.Medium) ?? throw new InvalidEntryMediaException("The thumbnail could not be created.");
        byte[] thumbnailBytes = Encode(thumbnail, encodedFormat);

        await File.WriteAllBytesAsync(Path.Combine(directory, storedName), originalBytes);
        await File.WriteAllBytesAsync(Path.Combine(directory, thumbnailName), thumbnailBytes);

        return new EntryMediaStoredFileViewModel
        {
            StoredFileName = storedName,
            ThumbnailFileName = thumbnailName,
            ContentType = contentType,
            SizeBytes = originalBytes.Length,
            Width = bitmap.Width,
            Height = bitmap.Height,
            ThumbnailWidth = thumbnailWidth,
            ThumbnailHeight = thumbnailHeight
        };
    }

    public async Task<EntryMediaFileViewModel?> ReadAsync(int worldId, int entryId, string fileName, string contentType, string originalFileName)
    {
        string path = Path.Combine(GetDirectory(worldId, entryId), fileName);
        if (!File.Exists(path))
            return null;

        byte[] bytes = await File.ReadAllBytesAsync(path);
        return new EntryMediaFileViewModel
        {
            Bytes = bytes,
            ContentType = contentType,
            OriginalFileName = originalFileName
        };
    }

    public Task DeleteAsync(int worldId, int entryId, string fileName)
    {
        string path = Path.Combine(GetDirectory(worldId, entryId), fileName);
        if (File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }

    private string GetDirectory(int worldId, int entryId) =>
        Path.Combine(environment.ContentRootPath, "App_Data", "EntryMedia", worldId.ToString(), entryId.ToString());

    private static SKEncodedImageFormat? DetectFormat(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return SKEncodedImageFormat.Jpeg;
        if (bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return SKEncodedImageFormat.Png;
        if (bytes.Length >= 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P')
            return SKEncodedImageFormat.Webp;
        return null;
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static (int Width, int Height) GetThumbnailSize(int width, int height, int maxWidth, int maxHeight)
    {
        if (width <= 0 || height <= 0)
            return (1, 1);
        double scale = Math.Min(maxWidth / (double)width, maxHeight / (double)height);
        scale = Math.Min(scale, 1d);
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}
