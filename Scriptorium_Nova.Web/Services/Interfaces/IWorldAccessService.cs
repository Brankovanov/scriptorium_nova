using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldAccessService
{
    Task<WorldRole> RequireRoleAsync(int worldId, WorldRole minimum);
}