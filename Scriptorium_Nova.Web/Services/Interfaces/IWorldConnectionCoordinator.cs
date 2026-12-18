namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IWorldConnectionCoordinator
{
    // Group operations must run inside SynchronizeAsync, including the authorization or removal transaction.
    Task<T> SynchronizeAsync<T>(Func<Task<T>> operation);
    Task JoinAsync(string connectionId, string userId, int worldId);
    Task LeaveAsync(string connectionId, int worldId);
    Task DisconnectAsync(string connectionId);
    Task RemoveMemberAsync(int worldId, string userId);
    Task RemoveWorldAsync(int worldId);
    Task ReconcileAsync(Func<int, string, Task<bool>> hasAccess);
}
