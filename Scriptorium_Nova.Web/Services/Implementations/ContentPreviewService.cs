using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ContentPreviewService : IContentPreviewService
{
    private readonly IWorldAccessService worldAccess;
    private readonly IContentRenderingService contentRenderingService;

    public ContentPreviewService(
        IWorldAccessService worldAccess,
        IContentRenderingService contentRenderingService)
    {
        this.worldAccess = worldAccess;
        this.contentRenderingService = contentRenderingService;
    }

    public async Task<string> RenderPreviewAsync(int worldId, string? markdown)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Author);
        return await contentRenderingService.RenderAsync(worldId, markdown);
    }
}
