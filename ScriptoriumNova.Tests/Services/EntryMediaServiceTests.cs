using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryMediaServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task UploadAsync_ReaderCannotUploadAndOtherWorldEntryIsNotFound()
    {
        int worldId;
        int entryId;
        int authorWorldId;
        int otherEntryId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "reader");
            World world = TestData.AddWorld(setup, "reader", "Reader world");
            world.Members.Single().Role = WorldRole.Reader;
            setup.SaveChanges();
            worldId = world.Id;
            entryId = TestData.AddEntry(setup, world.Id, "reader").Id;

            TestData.AddUser(setup, "owner");
            World other = TestData.AddWorld(setup, "owner", "Other world");
            otherEntryId = TestData.AddEntry(setup, other.Id, "owner").Id;

            TestData.AddUser(setup, "author");
            authorWorldId = TestData.AddWorld(setup, "author", "Author world").Id;
        }

        await using ApplicationDbContext context = factory.CreateContext();
        IEntryMediaStorage storage = Substitute.For<IEntryMediaStorage>();
        EntryMediaService service = CreateService(context, "reader", storage);
        using MemoryStream stream = new([0xFF, 0xD8, 0xFF, 0xE0]);
        IFormFile file = new FormFile(stream, 0, stream.Length, "file", "fake.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        await Assert.ThrowsAsync<ForbiddenException>(() => service.UploadAsync(worldId, entryId, file));

        EntryMediaService authorService = CreateService(context, "author", storage);
        await Assert.ThrowsAsync<NotFoundException>(() => authorService.UploadAsync(authorWorldId, otherEntryId, file));
    }

    [Fact]
    public async Task StoreAsync_RejectsTextFileWithImageContentTypeBySignature()
    {
        IWebHostEnvironment environment = Substitute.For<IWebHostEnvironment>();
        environment.ContentRootPath.Returns(Path.GetTempPath());
        EntryMediaStorage storage = new(environment);
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes("plain text, not an image"));
        IFormFile file = new FormFile(stream, 0, stream.Length, "file", "fake.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        await Assert.ThrowsAsync<InvalidEntryMediaException>(() => storage.StoreAsync(1, 1, file));
    }

    [Fact]
    public async Task UploadAsync_AuthorCreatesFirstCoverAndSetCoverClearsPreviousCover()
    {
        int worldId;
        int entryId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "author");
            World world = TestData.AddWorld(setup, "author", "Author world");
            world.Members.Single().Role = WorldRole.Author;
            worldId = world.Id;
            entryId = TestData.AddEntry(setup, world.Id, "author").Id;
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        IEntryMediaStorage storage = Substitute.For<IEntryMediaStorage>();
        storage.StoreAsync(worldId, entryId, Arg.Any<IFormFile>()).Returns(new EntryMediaStoredFileViewModel
        {
            StoredFileName = "one.jpg",
            ThumbnailFileName = "one-thumb.jpg",
            ContentType = "image/jpeg",
            SizeBytes = 100,
            Width = 640,
            Height = 480,
            ThumbnailWidth = 320,
            ThumbnailHeight = 240
        });
        EntryMediaService service = CreateService(context, "author", storage);
        using MemoryStream stream = new([0xFF, 0xD8, 0xFF, 0xE0]);
        IFormFile file = new FormFile(stream, 0, stream.Length, "file", "first.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        int firstId = await service.UploadAsync(worldId, entryId, file);
        EntryMedia first = await context.EntryMedia.SingleAsync();
        Assert.True(first.IsCover);

        storage.StoreAsync(worldId, entryId, Arg.Any<IFormFile>()).Returns(new EntryMediaStoredFileViewModel
        {
            StoredFileName = "two.png",
            ThumbnailFileName = "two-thumb.png",
            ContentType = "image/png",
            SizeBytes = 120,
            Width = 800,
            Height = 600,
            ThumbnailWidth = 320,
            ThumbnailHeight = 240
        });
        int secondId = await service.UploadAsync(worldId, entryId, file);

        Assert.True(await service.SetCoverAsync(worldId, entryId, secondId));
        Assert.False(await context.EntryMedia.AsNoTracking().Where(media => media.Id == firstId).Select(media => media.IsCover).SingleAsync());
        Assert.True(await context.EntryMedia.AsNoTracking().Where(media => media.Id == secondId).Select(media => media.IsCover).SingleAsync());
    }

    [Fact]
    public async Task DeleteAsync_CoverReplacementIsApplied()
    {
        int worldId;
        int entryId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "author");
            World world = TestData.AddWorld(setup, "author", "Author world");
            world.Members.Single().Role = WorldRole.Author;
            worldId = world.Id;
            entryId = TestData.AddEntry(setup, world.Id, "author").Id;
            setup.EntryMedia.AddRange(
                new EntryMedia { EntryId = entryId, WorldId = worldId, UploadedById = "author", OriginalFileName = "one.jpg", StoredFileName = "one.jpg", ThumbnailFileName = "one-thumb.jpg", ContentType = "image/jpeg", IsCover = true, SizeBytes = 100, Width = 100, Height = 100, ThumbnailWidth = 100, ThumbnailHeight = 100 },
                new EntryMedia { EntryId = entryId, WorldId = worldId, UploadedById = "author", OriginalFileName = "two.jpg", StoredFileName = "two.jpg", ThumbnailFileName = "two-thumb.jpg", ContentType = "image/jpeg", IsCover = false, SizeBytes = 100, Width = 100, Height = 100, ThumbnailWidth = 100, ThumbnailHeight = 100 });
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        IEntryMediaStorage storage = Substitute.For<IEntryMediaStorage>();
        EntryMediaService service = CreateService(context, "author", storage);
        EntryMedia cover = await context.EntryMedia.Where(media => media.IsCover).SingleAsync();

        Assert.True(await service.DeleteAsync(worldId, entryId, cover.Id));
        EntryMedia replacement = await context.EntryMedia.SingleAsync();
        Assert.True(replacement.IsCover);
        await storage.Received(1).DeleteAsync(worldId, entryId, "one.jpg");
        await storage.Received(1).DeleteAsync(worldId, entryId, "one-thumb.jpg");
    }

    private static EntryMediaService CreateService(ApplicationDbContext context, string userId, IEntryMediaStorage storage)
    {
        ICurrentUserService currentUser = TestData.CurrentUser(userId);
        return new EntryMediaService(context, currentUser, new WorldAccessService(context, currentUser), storage);
    }
}
