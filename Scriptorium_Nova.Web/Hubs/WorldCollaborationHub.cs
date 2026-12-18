using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Hubs;

[Authorize]
public sealed class WorldCollaborationHub : Hub
{
    private readonly IWorldAccessService access;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldConnectionCoordinator connections;
    private readonly IHubSessionValidator sessions;
    private readonly ILiveEntryWatchService watches;
    private readonly ILogger<WorldCollaborationHub> logger;

    public WorldCollaborationHub(IWorldAccessService access, ICurrentUserService currentUser,
        IWorldConnectionCoordinator connections, IHubSessionValidator sessions, ILiveEntryWatchService watches,
        ILogger<WorldCollaborationHub> logger)
    {
        this.access = access;
        this.currentUser = currentUser;
        this.connections = connections;
        this.sessions = sessions;
        this.watches = watches;
        this.logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        if (!await sessions.IsValidAsync(Context.User))
        {
            Context.Abort();
            return;
        }

        DateTimeOffset? expiresAt = await GetExpirationAsync();
        if (expiresAt == null || !await watches.TrackAsync(Context, currentUser.GetRequiredUserId(), expiresAt.Value))
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }

    public Task JoinWorld(int worldId) => connections.SynchronizeAsync(async () =>
    {
        if (!await sessions.IsValidAsync(Context.User))
        {
            Context.Abort();
            return false;
        }

        try
        {
            await access.RequireRoleAsync(worldId, WorldRole.Reader);
        }
        catch (NotFoundException)
        {
            logger.LogInformation("World collaboration join denied for world {WorldId}.", worldId);
            return false;
        }

        await connections.JoinAsync(Context.ConnectionId, currentUser.GetRequiredUserId(), worldId);
        return true;
    });

    public Task<bool> JoinEntry(int worldId, int entryId) => connections.SynchronizeAsync(async () =>
    {
        DateTimeOffset? expiresAt = await GetExpirationAsync();
        if (expiresAt == null || !await sessions.IsValidAsync(Context.User))
        {
            Context.Abort();
            return false;
        }

        string userId = currentUser.GetRequiredUserId();
        if (!await watches.WatchAsync(Context, userId, worldId, entryId, expiresAt.Value)) return false;
        try
        {
            await connections.JoinAsync(Context.ConnectionId, userId, worldId);
        }
        catch
        {
            watches.StopWatching(Context.ConnectionId);
            throw;
        }
        return true;
    });

    public Task LeaveWorld(int worldId) => connections.SynchronizeAsync(async () =>
    {
        watches.StopWatching(Context.ConnectionId);
        await connections.LeaveAsync(Context.ConnectionId, worldId);
        return true;
    });

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        watches.Forget(Context.ConnectionId);
        await connections.SynchronizeAsync(async () =>
        {
            await connections.DisconnectAsync(Context.ConnectionId);
            return true;
        });
        await base.OnDisconnectedAsync(exception);
    }

    private async Task<DateTimeOffset?> GetExpirationAsync()
    {
        HttpContext? http = Context.GetHttpContext();
        AuthenticateResult? ticket = http == null ? null : await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        return ticket?.Properties?.ExpiresUtc;
    }
}
