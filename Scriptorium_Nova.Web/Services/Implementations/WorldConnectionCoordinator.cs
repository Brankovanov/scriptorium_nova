using Microsoft.AspNetCore.SignalR;
using Scriptorium_Nova.Web.Hubs;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class WorldConnectionCoordinator : IWorldConnectionCoordinator
{
    private readonly IHubContext<WorldCollaborationHub> hub;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<string, Dictionary<int, string>> connections = new();

    public WorldConnectionCoordinator(IHubContext<WorldCollaborationHub> hub) => this.hub = hub;

    public async Task<T> SynchronizeAsync<T>(Func<Task<T>> operation)
    {
        await gate.WaitAsync();
        try { return await operation(); }
        finally { gate.Release(); }
    }

    public async Task JoinAsync(string connectionId, string userId, int worldId)
    {
        await hub.Groups.AddToGroupAsync(connectionId, GroupName(worldId));
        if (!connections.TryGetValue(connectionId, out var worlds))
        {
            worlds = new Dictionary<int, string>();
            connections.Add(connectionId, worlds);
        }
        worlds[worldId] = userId;
    }

    public async Task LeaveAsync(string connectionId, int worldId)
    {
        await hub.Groups.RemoveFromGroupAsync(connectionId, GroupName(worldId));
        Forget(connectionId, worldId);
    }

    public Task DisconnectAsync(string connectionId)
    {
        connections.Remove(connectionId);
        return Task.CompletedTask;
    }

    public async Task RemoveMemberAsync(int worldId, string userId)
    {
        string[] matching = connections.Where(item => item.Value.TryGetValue(worldId, out string? memberId) && memberId == userId)
            .Select(item => item.Key).ToArray();
        foreach (string connectionId in matching)
        {
            await hub.Groups.RemoveFromGroupAsync(connectionId, GroupName(worldId));
            Forget(connectionId, worldId);
        }
    }

    public async Task RemoveWorldAsync(int worldId)
    {
        string[] matching = connections.Where(item => item.Value.ContainsKey(worldId)).Select(item => item.Key).ToArray();
        foreach (string connectionId in matching)
        {
            await hub.Groups.RemoveFromGroupAsync(connectionId, GroupName(worldId));
            Forget(connectionId, worldId);
        }
    }

    public async Task ReconcileAsync(Func<int, string, Task<bool>> hasAccess)
    {
        var memberships = connections.SelectMany(connection => connection.Value.Select(world =>
            (ConnectionId: connection.Key, WorldId: world.Key, UserId: world.Value))).ToArray();
        foreach (var membership in memberships)
        {
            if (!await hasAccess(membership.WorldId, membership.UserId))
            {
                await hub.Groups.RemoveFromGroupAsync(membership.ConnectionId, GroupName(membership.WorldId));
                Forget(membership.ConnectionId, membership.WorldId);
            }
        }
    }

    private void Forget(string connectionId, int worldId)
    {
        if (!connections.TryGetValue(connectionId, out var worlds)) return;
        worlds.Remove(worldId);
        if (worlds.Count == 0) connections.Remove(connectionId);
    }

    private static string GroupName(int worldId) => $"world:{worldId}";
}
