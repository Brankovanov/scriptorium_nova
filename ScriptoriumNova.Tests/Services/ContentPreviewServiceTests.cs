using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class ContentPreviewServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task RenderPreviewAsync_RendersMarkdownAndSameWorldCrossLinksForAuthors()
    {
        (int worldId, int entryId) = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();
        ContentPreviewService service = CreateService(context, "author");

        string html = await service.RenderPreviewAsync(worldId, "See [[The Citadel]] and **stay**.");

        Assert.Contains($"href=\"/Entries/Details/{entryId}\"", html);
        Assert.Contains("<strong>stay</strong>", html);
    }

    [Fact]
    public async Task RenderPreviewAsync_SanitizesHostileMarkdown()
    {
        (int worldId, _) = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();
        ContentPreviewService service = CreateService(context, "author");

        string html = await service.RenderPreviewAsync(worldId,
            "<script>alert('xss')</script> [run](javascript:alert%281%29)");

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public async Task RenderPreviewAsync_ReaderCannotPreviewAuthoringContent()
    {
        (int worldId, _) = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();
        ContentPreviewService service = CreateService(context, "reader");

        await Assert.ThrowsAsync<ForbiddenException>(() => service.RenderPreviewAsync(worldId, "content"));
    }

    [Fact]
    public async Task RenderPreviewAsync_NonMemberCannotPreviewWorldContent()
    {
        (int worldId, _) = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();
        ContentPreviewService service = CreateService(context, "outsider");

        await Assert.ThrowsAsync<NotFoundException>(() => service.RenderPreviewAsync(worldId, "content"));
    }

    private (int WorldId, int EntryId) SeedWorld()
    {
        using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, "owner");
        TestData.AddUser(context, "author");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "outsider");
        World world = TestData.AddWorld(context, "owner");
        TestData.AddMember(context, world.Id, "author", WorldRole.Author);
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner", "The Citadel");
        return (world.Id, entry.Id);
    }

    private static ContentPreviewService CreateService(ApplicationDbContext context, string userId)
    {
        WorldAccessService worldAccess = new(context, TestData.CurrentUser(userId));
        ContentRenderingService rendering = new(
            new EntryLinkResolver(context, worldAccess),
            new ContentRenderer());
        return new ContentPreviewService(worldAccess, rendering);
    }
}
