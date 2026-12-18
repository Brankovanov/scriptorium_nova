namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IEntryLinkResolver
{
    Task<string?> ResolveAsync(string? markdown, int worldId);
}
