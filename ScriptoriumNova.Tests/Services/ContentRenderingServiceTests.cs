using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class ContentRenderingServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task RenderAsync_RendersSanitizedMarkdownAndLinksForWorldReader()
    {
        (int worldId, int entryId) = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();
        ContentRenderingService service = CreateService(context, "reader");

        string html = await service.RenderAsync(worldId,
            "See [[The Citadel]] and **stay**. <img src=x onerror=alert('xss')>");

        Assert.Contains($"href=\"/Entries/Details/{entryId}\"", html);
        Assert.Contains("<strong>stay</strong>", html);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;img", html);
    }

    [Fact]
    public async Task RenderAsync_NonMemberCannotRenderWorldContent()
    {
        (int worldId, _) = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();
        ContentRenderingService service = CreateService(context, "outsider");

        await Assert.ThrowsAsync<NotFoundException>(() => service.RenderAsync(worldId, "content"));
    }

    private (int WorldId, int EntryId) SeedWorld()
    {
        using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "outsider");
        World world = TestData.AddWorld(context, "owner");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner", "The Citadel");
        return (world.Id, entry.Id);
    }

    private static ContentRenderingService CreateService(ApplicationDbContext context, string userId)
    {
        WorldAccessService access = new(context, TestData.CurrentUser(userId));
        return new ContentRenderingService(new EntryLinkResolver(context, access), new ContentRenderer());
    }
}
