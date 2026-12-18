using Microsoft.AspNetCore.SignalR;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface ILiveEntryWatchService
{
    Task<bool> TrackAsync(HubCallerContext caller, string userId, DateTimeOffset expiresAt);
    Task<bool> WatchAsync(HubCallerContext caller, string userId, int worldId, int entryId, DateTimeOffset expiresAt);
    void StopWatching(string connectionId);
    void Forget(string connectionId);
}
