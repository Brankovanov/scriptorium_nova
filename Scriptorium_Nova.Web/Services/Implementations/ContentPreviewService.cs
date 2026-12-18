using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ContentPreviewService : IContentPreviewService
{
    private readonly IWorldAccessService worldAccess;
    private readonly IEntryLinkResolver entryLinkResolver;
    private readonly IContentRenderer contentRenderer;

    public ContentPreviewService(
        IWorldAccessService worldAccess,
        IEntryLinkResolver entryLinkResolver,
        IContentRenderer contentRenderer)
    {
        this.worldAccess = worldAccess;
        this.entryLinkResolver = entryLinkResolver;
        this.contentRenderer = contentRenderer;
    }

    public async Task<string> RenderPreviewAsync(int worldId, string? markdown)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        string? resolvedMarkdown = await entryLinkResolver.ResolveAsync(markdown, worldId);
        return contentRenderer.Render(resolvedMarkdown);
    }
}
