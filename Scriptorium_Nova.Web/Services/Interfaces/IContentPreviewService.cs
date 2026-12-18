namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IContentPreviewService
{
    Task<string> RenderPreviewAsync(int worldId, string? markdown);
}
