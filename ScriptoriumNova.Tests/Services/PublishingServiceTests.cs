using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Publishing;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class PublishingServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task GetGalleryAsync_ListsOnlyPublicWorldsAndPublishedEntryCounts()
    {
        string publicSlug;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World publicWorld = TestData.AddWorld(setup, "owner", "Public world");
            publicWorld.Visibility = WorldVisibility.Public;
            TestData.AddEntry(setup, publicWorld.Id, "owner", "Published one").IsPublished = true;
            TestData.AddEntry(setup, publicWorld.Id, "owner", "Draft one");
            setup.SaveChanges();
            publicSlug = publicWorld.Slug;

            World unlisted = TestData.AddWorld(setup, "owner", "Unlisted world");
            unlisted.Visibility = WorldVisibility.Unlisted;
            unlisted.ShareToken = "test-token";
            TestData.AddEntry(setup, unlisted.Id, "owner", "Unlisted entry").IsPublished = true;
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        IReadOnlyList<PublicWorldSummaryDto> worlds = await CreateService(context).GetGalleryAsync();

        PublicWorldSummaryDto world = Assert.Single(worlds);
        Assert.Equal(publicSlug, world.Slug);
        Assert.Equal("Public world", world.Name);
        Assert.Equal(1, world.EntryCount);
    }

    [Fact]
    public async Task PublicReadMethods_HidePrivateWorldsAndRequireCorrectUnlistedToken()
    {
        int privateWorldId;
        int unlistedWorldId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            privateWorldId = TestData.AddWorld(setup, "owner", "Private world").Id;
            World unlisted = TestData.AddWorld(setup, "owner", "Unlisted world");
            unlisted.Visibility = WorldVisibility.Unlisted;
            unlisted.ShareToken = "correct-token";
            unlistedWorldId = unlisted.Id;
            TestData.AddEntry(setup, unlisted.Id, "owner", "Published entry").IsPublished = true;
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        PublishingService service = CreateService(context);
        string privateSlug = await context.Worlds.Where(world => world.Id == privateWorldId).Select(world => world.Slug).SingleAsync();
        string unlistedSlug = await context.Worlds.Where(world => world.Id == unlistedWorldId).Select(world => world.Slug).SingleAsync();

        Assert.Null(await service.GetWorldAsync(privateSlug, null));
        Assert.Null(await service.GetWorldAsync(unlistedSlug, null));
        Assert.Null(await service.GetWorldAsync(unlistedSlug, "incorrect-token"));
        Assert.Equal(WorldVisibility.Unlisted, (await service.GetWorldAsync(unlistedSlug, "correct-token"))?.Visibility);
        Assert.NotNull(await service.GetEntriesAsync(unlistedSlug, "correct-token", new PublicEntryQuery()));
        Assert.Null(await service.GetEntriesAsync(unlistedSlug, "incorrect-token", new PublicEntryQuery()));
    }

    [Fact]
    public async Task GetEntriesAsync_FiltersSearchTypeAndTagWithoutReturningUnpublishedEntries()
    {
        string slug;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World world = TestData.AddWorld(setup, "owner", "Published world");
            world.Visibility = WorldVisibility.Public;
            slug = world.Slug;
            Entry published = TestData.AddEntry(setup, world.Id, "owner", "Bright Citadel");
            published.IsPublished = true;
            Entry draft = TestData.AddEntry(setup, world.Id, "owner", "Bright Secret");
            Tag tag = new() { WorldId = world.Id, Name = "ancient" };
            setup.Tags.Add(tag);
            setup.SaveChanges();
            setup.EntryTags.AddRange(
                new EntryTag { EntryId = published.Id, TagId = tag.Id, WorldId = world.Id },
                new EntryTag { EntryId = draft.Id, TagId = tag.Id, WorldId = world.Id });
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        PublishingService service = CreateService(context);
        PagedResult<PublicEntrySummaryDto>? result = await service.GetEntriesAsync(slug, null,
            new PublicEntryQuery { SearchTerm = "Bright", Type = "Faction", Tag = "ANCIENT", PageSize = 1 });

        Assert.NotNull(result);
        PublicEntrySummaryDto entry = Assert.Single(result.Items);
        Assert.Equal("Bright Citadel", entry.Name);
        Assert.Equal(new[] { "ancient" }, entry.Tags);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task PublicEntryDetails_FilterUnpublishedLinksTagsAndRelationships()
    {
        string slug;
        int publishedId;
        int otherPublishedId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World world = TestData.AddWorld(setup, "owner", "Crosslink world");
            world.Visibility = WorldVisibility.Public;
            slug = world.Slug;
            Entry published = TestData.AddEntry(setup, world.Id, "owner", "Visible Citadel");
            Entry otherPublished = TestData.AddEntry(setup, world.Id, "owner", "Visible Harbor");
            Entry unpublished = TestData.AddEntry(setup, world.Id, "owner", "Secret Archive");
            published.IsPublished = true;
            otherPublished.IsPublished = true;
            published.Details = "See [[Visible Harbor]] and [[Secret Archive]].";
            publishedId = published.Id;
            otherPublishedId = otherPublished.Id;

            Tag tag = new() { WorldId = world.Id, Name = "public-tag" };
            setup.Tags.Add(tag);
            RelationshipType type = new() { WorldId = world.Id, Name = "based in", InverseName = "base of" };
            setup.RelationshipTypes.Add(type);
            setup.SaveChanges();
            setup.EntryTags.AddRange(
                new EntryTag { EntryId = published.Id, TagId = tag.Id, WorldId = world.Id },
                new EntryTag { EntryId = unpublished.Id, TagId = tag.Id, WorldId = world.Id });
            setup.Relationships.AddRange(
                new Relationship
                {
                    SourceEntryId = published.Id,
                    TargetEntryId = otherPublished.Id,
                    RelationshipTypeId = type.Id,
                    WorldId = world.Id
                },
                new Relationship
                {
                    SourceEntryId = published.Id,
                    TargetEntryId = unpublished.Id,
                    RelationshipTypeId = type.Id,
                    WorldId = world.Id
                });
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        PublishingService service = CreateService(context);
        PublicEntryDto entry = Assert.IsType<PublicEntryDto>(await service.GetEntryAsync(slug, null, publishedId));
        string renderedDetails = Assert.IsType<string>(entry.RenderedDetails);

        Assert.Contains($"href=\"/public/worlds/{slug}/entries/{otherPublishedId}\"", renderedDetails);
        Assert.Contains("Missing page: Secret Archive", renderedDetails);
        Assert.DoesNotContain("/entries/", renderedDetails.Replace($"/entries/{otherPublishedId}", string.Empty));
        Assert.Equal(new[] { "public-tag" }, entry.Tags);
        PublicRelationshipDto relationship = Assert.Single(entry.Relationships);
        Assert.Equal("Visible Harbor", relationship.TargetEntryName);
        Assert.Equal("base of", relationship.InverseName);
        Assert.Null(await service.GetEntryAsync(slug, null, 0));

        IReadOnlyList<PublicTagDto> tags = Assert.IsAssignableFrom<IReadOnlyList<PublicTagDto>>(await service.GetTagsAsync(slug, null));
        Assert.Equal(1, Assert.Single(tags).EntryCount);
        IReadOnlyList<PublicRelationshipDto> relationships = Assert.IsAssignableFrom<IReadOnlyList<PublicRelationshipDto>>(
            await service.GetRelationshipsAsync(slug, null));
        Assert.Single(relationships);
    }

    [Fact]
    public async Task GetEntriesAsync_PagingCountsOnlyPublishedEntriesAndClampsPage()
    {
        string slug;
        int expectedSecondId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World world = TestData.AddWorld(setup, "owner", "Paged world");
            world.Visibility = WorldVisibility.Public;
            slug = world.Slug;
            Entry first = TestData.AddEntry(setup, world.Id, "owner", "Alpha published");
            Entry second = TestData.AddEntry(setup, world.Id, "owner", "Beta published");
            TestData.AddEntry(setup, world.Id, "owner", "Hidden between");
            first.IsPublished = true;
            second.IsPublished = true;
            expectedSecondId = second.Id;
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        PublishingService service = CreateService(context);
        PagedResult<PublicEntrySummaryDto>? secondPage = await service.GetEntriesAsync(slug, null,
            new PublicEntryQuery { Page = 2, PageSize = 1 });
        PagedResult<PublicEntrySummaryDto>? pastEnd = await service.GetEntriesAsync(slug, null,
            new PublicEntryQuery { Page = 99, PageSize = 1 });

        Assert.NotNull(secondPage);
        Assert.Equal(2, secondPage.TotalCount);
        Assert.Equal(expectedSecondId, Assert.Single(secondPage.Items).Id);
        Assert.NotNull(pastEnd);
        Assert.Equal(2, pastEnd.Page);
        Assert.Equal(expectedSecondId, Assert.Single(pastEnd.Items).Id);
    }

    [Fact]
    public async Task IsOriginAllowedAsync_RequiresExactConfiguredOriginAndUnlistedToken()
    {
        string slug;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World world = TestData.AddWorld(setup, "owner", "Configured world");
            world.Visibility = WorldVisibility.Unlisted;
            world.ShareToken = "share-token";
            world.AllowedOrigins = "https://reader.example\nhttp://localhost:5173";
            slug = world.Slug;
            setup.SaveChanges();
        }

        await using ApplicationDbContext context = factory.CreateContext();
        PublishingService service = CreateService(context);

        Assert.True(await service.IsOriginAllowedAsync(slug, "share-token", "https://reader.example"));
        Assert.False(await service.IsOriginAllowedAsync(slug, null, "https://reader.example"));
        Assert.False(await service.IsOriginAllowedAsync(slug, "share-token", "https://reader.example.attacker.invalid"));
        Assert.False(await service.IsOriginAllowedAsync(slug, "share-token", "https://reader.example/"));
    }

    [Fact]
    public async Task GetMediaAsync_OnlyReturnsMediaForPublishedEntriesInAccessibleWorld()
    {
        string slug;
        int publishedId;
        int unpublishedId;
        int publishedMediaId;
        using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            World world = TestData.AddWorld(setup, "owner", "Public media world");
            world.Visibility = WorldVisibility.Public;
            slug = world.Slug;
            Entry published = TestData.AddEntry(setup, world.Id, "owner", "Published entry");
            published.IsPublished = true;
            Entry unpublished = TestData.AddEntry(setup, world.Id, "owner", "Unpublished entry");
            setup.SaveChanges();
            EntryMedia media = new()
            {
                EntryId = published.Id,
                WorldId = world.Id,
                UploadedById = "owner",
                OriginalFileName = "cover.png",
                StoredFileName = "cover.png",
                ThumbnailFileName = "cover-thumb.png",
                ContentType = "image/png",
                SizeBytes = 100,
                Width = 100,
                Height = 100,
                ThumbnailWidth = 100,
                ThumbnailHeight = 100,
                IsCover = true
            };
            setup.EntryMedia.Add(media);
            setup.SaveChanges();
            publishedId = published.Id;
            unpublishedId = unpublished.Id;
            publishedMediaId = media.Id;
        }

        await using ApplicationDbContext context = factory.CreateContext();
        IEntryMediaStorage storage = Substitute.For<IEntryMediaStorage>();
        storage.ReadAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(new Scriptorium_Nova.Web.ViewModels.Entries.EntryMediaFileViewModel
            {
                Bytes = [1, 2, 3],
                ContentType = "image/png",
                OriginalFileName = "cover.png"
            });
        PublishingService service = new(context, new ContentRenderer(), storage);

        Assert.NotNull(await service.GetMediaAsync(slug, null, publishedId, publishedMediaId, true));
        Assert.Null(await service.GetMediaAsync(slug, null, unpublishedId, publishedMediaId, false));
        Assert.Null(await service.GetMediaAsync("missing", null, publishedId, publishedMediaId, false));
    }

    private static PublishingService CreateService(ApplicationDbContext context) =>
        new(context, new ContentRenderer());
}
