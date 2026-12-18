using System.Collections.Concurrent;
using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Hubs;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class LiveEntryWatchService : BackgroundService, ILiveEntryWatchService
{
    private readonly IServiceScopeFactory scopes;
    private readonly IHubContext<WorldCollaborationHub> hub;
    private readonly IWorldConnectionCoordinator connections;
    private readonly ILogger<LiveEntryWatchService> logger;
    private readonly ConcurrentDictionary<string, Watch> watches = new();

    public LiveEntryWatchService(IServiceScopeFactory scopes, IHubContext<WorldCollaborationHub> hub,
        IWorldConnectionCoordinator connections, ILogger<LiveEntryWatchService> logger)
    {
        this.scopes = scopes;
        this.hub = hub;
        this.connections = connections;
        this.logger = logger;
    }

    public Task<bool> TrackAsync(HubCallerContext caller, string userId, DateTimeOffset expiresAt) =>
        RegisterAsync(new Watch(caller, caller.User, userId, null, null, expiresAt));

    public Task<bool> WatchAsync(HubCallerContext caller, string userId, int worldId, int entryId,
        DateTimeOffset expiresAt) => RegisterAsync(new Watch(caller, caller.User, userId, worldId, entryId, expiresAt));

    private async Task<bool> RegisterAsync(Watch watch)
    {
        HubCallerContext caller = watch.Caller;
        CancellationToken cancellationToken = caller.ConnectionAborted;
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        EntryVersion? version = await ReadAuthorizedVersionAsync(scope.ServiceProvider, watch, cancellationToken);
        if (version == null) return false;
        watch.Version = version;
        await transaction.CommitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        watches[caller.ConnectionId] = watch;
        if (cancellationToken.IsCancellationRequested)
        {
            ((ICollection<KeyValuePair<string, Watch>>)watches).Remove(new(caller.ConnectionId, watch));
            cancellationToken.ThrowIfCancellationRequested();
        }
        return true;
    }

    public void StopWatching(string connectionId)
    {
        if (watches.TryGetValue(connectionId, out Watch? current))
        {
            var session = new Watch(current.Caller, current.Principal, current.UserId, null, null, current.ExpiresAt)
            {
                Version = new EntryVersion(Guid.Empty, 0, null)
            };
            watches.TryUpdate(connectionId, session, current);
        }
    }

    public void Forget(string connectionId) => watches.TryRemove(connectionId, out _);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RefreshOnceAsync(stoppingToken);
            try
            {
                await connections.SynchronizeAsync(async () =>
                {
                    await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    await connections.ReconcileAsync((worldId, userId) => context.WorldMembers.AsNoTracking()
                        .AnyAsync(member => member.WorldId == worldId && member.UserId == userId &&
                            member.World.DeletedOn == null, stoppingToken));
                    return true;
                });
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "World group reconciliation failed; it will be retried.");
            }
        }
    }

    public async Task RefreshOnceAsync(CancellationToken cancellationToken = default)
    {
        await Parallel.ForEachAsync(watches.ToArray(), new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = 8
        }, async (item, token) =>
        {
            try
            {
                await RefreshAsync(item.Key, item.Value, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Live entry delivery failed for connection {ConnectionId}; disconnecting.", item.Key);
                RemoveAndAbort(item.Key, item.Value);
            }
        });
    }

    private async Task RefreshAsync(string connectionId, Watch watch, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        EntryVersion? version = await ReadAuthorizedVersionAsync(scope.ServiceProvider, watch, cancellationToken);
        if (version == null)
        {
            RemoveAndAbort(connectionId, watch);
            return;
        }

        if (version != watch.Version && watches.TryGetValue(connectionId, out Watch? current) && ReferenceEquals(current, watch))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await hub.Clients.Client(connectionId).SendAsync("EntryChanged", timeout.Token);
            watch.Version = version;
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<EntryVersion?> ReadAuthorizedVersionAsync(IServiceProvider services, Watch watch,
        CancellationToken cancellationToken)
    {
        if (watch.ExpiresAt <= DateTimeOffset.UtcNow ||
            !await services.GetRequiredService<IHubSessionValidator>().IsValidAsync(watch.Principal)) return null;
        if (!watch.EntryId.HasValue) return new EntryVersion(Guid.Empty, 0, null);

        var context = services.GetRequiredService<ApplicationDbContext>();
        return await context.Entries.AsNoTracking()
            .Where(entry => entry.Id == watch.EntryId && entry.WorldId == watch.WorldId &&
                context.WorldMembers.Any(member => member.WorldId == entry.WorldId && member.UserId == watch.UserId))
            .Select(entry => new EntryVersion(entry.RowVersion, entry.Comments.Count(),
                entry.Comments.Max(comment => (int?)comment.Id)))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private void RemoveAndAbort(string connectionId, Watch watch)
    {
        if (((ICollection<KeyValuePair<string, Watch>>)watches).Remove(new(connectionId, watch))) watch.Caller.Abort();
    }

    private sealed class Watch(HubCallerContext caller, ClaimsPrincipal? principal, string userId, int? worldId,
        int? entryId, DateTimeOffset expiresAt)
    {
        public HubCallerContext Caller { get; } = caller;
        public ClaimsPrincipal? Principal { get; } = principal;
        public string UserId { get; } = userId;
        public int? WorldId { get; } = worldId;
        public int? EntryId { get; } = entryId;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public EntryVersion? Version { get; set; }
    }

    private sealed record EntryVersion(Guid RowVersion, int CommentCount, int? LastCommentId);
}
