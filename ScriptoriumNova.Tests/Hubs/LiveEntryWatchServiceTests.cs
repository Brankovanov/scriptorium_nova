using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Hubs;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Hubs;

public sealed class LiveEntryWatchServiceTests
{
    [Fact]
    public async Task SeparateInstancesDeliverChangesAndStopAfterRemoval()
    {
        var sessions = Substitute.For<IHubSessionValidator>();
        sessions.IsValidAsync(Arg.Any<ClaimsPrincipal?>()).Returns(true);
        using var host = new TestIdentityHost(services => services.AddSingleton(sessions));
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        var ownerCaller = Caller("owner-connection");
        var readerCaller = Caller("reader-connection");
        var ownerClient = Substitute.For<ISingleClientProxy>();
        var readerClient = Substitute.For<ISingleClientProxy>();
        var ownerService = Service(scope, "owner-connection", ownerClient);
        var readerService = Service(scope, "reader-connection", readerClient);

        Assert.True(await ownerService.WatchAsync(ownerCaller, "owner", world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
        Assert.True(await readerService.WatchAsync(readerCaller, "reader", world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
        entry.Summary = "Edited summary";
        await context.SaveChangesAsync();
        await ownerService.RefreshOnceAsync();
        await readerService.RefreshOnceAsync();
        await ownerClient.Received(1).SendCoreAsync("EntryChanged", Arg.Is<object?[]>(args => args.Length == 0), Arg.Any<CancellationToken>());
        await readerClient.Received(1).SendCoreAsync("EntryChanged", Arg.Is<object?[]>(args => args.Length == 0), Arg.Any<CancellationToken>());

        context.WorldMembers.Remove(context.WorldMembers.Single(member => member.WorldId == world.Id && member.UserId == "reader"));
        context.Comments.Add(new Comment { EntryId = entry.Id, AuthorId = "owner", Text = "New comment", CreatedOn = DateTime.UtcNow });
        await context.SaveChangesAsync();
        await ownerService.RefreshOnceAsync();
        await readerService.RefreshOnceAsync();
        await ownerClient.Received(2).SendCoreAsync("EntryChanged", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
        await readerClient.Received(1).SendCoreAsync("EntryChanged", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
        readerCaller.Received(1).Abort();
    }

    [Fact]
    public async Task ExpiredRevokedMissingAndTrashedAccessFailClosed()
    {
        bool valid = true;
        var sessions = Substitute.For<IHubSessionValidator>();
        sessions.IsValidAsync(Arg.Any<ClaimsPrincipal?>()).Returns(_ => valid);
        using var host = new TestIdentityHost(services => services.AddSingleton(sessions));
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        World world = TestData.AddUserWithWorld(context, "owner");
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        var caller = Caller("connection");
        var client = Substitute.For<ISingleClientProxy>();
        var service = Service(scope, "connection", client);

        Assert.False(await service.WatchAsync(caller, "outsider", world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
        Assert.False(await service.WatchAsync(caller, "owner", world.Id, entry.Id, DateTimeOffset.UtcNow.AddSeconds(-1)));
        Assert.True(await service.WatchAsync(caller, "owner", world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
        valid = false;
        entry.Summary = "Changed after revocation";
        await context.SaveChangesAsync();
        await service.RefreshOnceAsync();
        caller.Received(1).Abort();
        await client.DidNotReceive().SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
        valid = true;
        Assert.True(await service.WatchAsync(caller, "owner", world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
        world.DeletedOn = DateTime.UtcNow;
        await context.SaveChangesAsync();
        await service.RefreshOnceAsync();
        caller.Received(2).Abort();
        await client.DidNotReceive().SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IdleAndUnwatchedConnectionsAreStillRevoked()
    {
        bool valid = true;
        var sessions = Substitute.For<IHubSessionValidator>();
        sessions.IsValidAsync(Arg.Any<ClaimsPrincipal?>()).Returns(_ => valid);
        using var host = new TestIdentityHost(services => services.AddSingleton(sessions));
        using var scope = host.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        World world = TestData.AddUserWithWorld(context, "owner");
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        var caller = Caller("connection");
        var client = Substitute.For<ISingleClientProxy>();
        var service = Service(scope, "connection", client);

        Assert.True(await service.TrackAsync(caller, "owner", DateTimeOffset.UtcNow.AddHours(1)));
        valid = false;
        await service.RefreshOnceAsync();
        caller.Received(1).Abort();
        valid = true;
        Assert.True(await service.WatchAsync(caller, "owner", world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
        service.StopWatching("connection");
        valid = false;
        await service.RefreshOnceAsync();
        caller.Received(2).Abort();
        await client.DidNotReceive().SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    private static HubCallerContext Caller(string id)
    {
        var caller = Substitute.For<HubCallerContext>();
        caller.ConnectionId.Returns(id);
        return caller;
    }

    private static LiveEntryWatchService Service(IServiceScope scope, string id, ISingleClientProxy client)
    {
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        var clients = Substitute.For<IHubClients>();
        clients.Client(id).Returns(client);
        server.Clients.Returns(clients);
        return new LiveEntryWatchService(scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>(), server,
            Substitute.For<IWorldConnectionCoordinator>(), NullLogger<LiveEntryWatchService>.Instance);
    }
}
