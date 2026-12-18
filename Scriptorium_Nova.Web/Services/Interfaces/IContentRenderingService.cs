namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IContentRenderingService
{
    Task<string> RenderAsync(int worldId, string? markdown);
}
