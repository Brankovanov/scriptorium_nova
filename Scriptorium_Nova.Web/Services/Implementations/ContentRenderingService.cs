using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ContentRenderingService : IContentRenderingService
{
    private readonly IEntryLinkResolver entryLinkResolver;
    private readonly IContentRenderer contentRenderer;

    public ContentRenderingService(IEntryLinkResolver entryLinkResolver, IContentRenderer contentRenderer)
    {
        this.entryLinkResolver = entryLinkResolver;
        this.contentRenderer = contentRenderer;
    }

    public async Task<string> RenderAsync(int worldId, string? markdown)
    {
        string? resolvedMarkdown = await entryLinkResolver.ResolveAsync(markdown, worldId);
        return contentRenderer.Render(resolvedMarkdown);
    }
}
