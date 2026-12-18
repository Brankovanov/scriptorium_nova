using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IActivityLogService
{
    Task<IReadOnlyList<ActivityLogEntry>> GetWorldAsync(int worldId);
    Task<IReadOnlyList<ActivityLogEntry>> GetGlobalAsync();
}
