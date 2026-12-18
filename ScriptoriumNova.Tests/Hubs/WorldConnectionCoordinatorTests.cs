using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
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

public sealed class WorldConnectionCoordinatorTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task RemovingMemberRevokesEveryConnectionButNotOtherMembersOrWorlds()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        var groups = Substitute.For<IGroupManager>();
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        await coordinator.SynchronizeAsync(async () =>
        {
            await coordinator.JoinAsync("reader-one", "reader", world.Id);
            await coordinator.JoinAsync("reader-two", "reader", world.Id);
            await coordinator.JoinAsync("owner", "owner", world.Id);
            await coordinator.JoinAsync("reader-one", "reader", world.Id + 1);
            return true;
        });
        var user = TestData.CurrentUser("owner");
        var service = new WorldMembershipService(context, user, new WorldAccessService(context, user),
            new UpperInvariantLookupNormalizer(), coordinator);

        Assert.True((await service.RemoveMemberAsync(world.Id, "reader")).Succeeded);

        await groups.Received(1).RemoveFromGroupAsync("reader-one", $"world:{world.Id}", Arg.Any<CancellationToken>());
        await groups.Received(1).RemoveFromGroupAsync("reader-two", $"world:{world.Id}", Arg.Any<CancellationToken>());
        await groups.DidNotReceive().RemoveFromGroupAsync("owner", Arg.Any<string>(), Arg.Any<CancellationToken>());
        await groups.DidNotReceive().RemoveFromGroupAsync("reader-one", $"world:{world.Id + 1}", Arg.Any<CancellationToken>());
        Assert.False(await context.WorldMembers.AnyAsync(member => member.WorldId == world.Id && member.UserId == "reader"));
    }

    [Fact]
    public async Task ReconciliationEvictsConnectionsAfterRemoteMembershipOrWorldChanges()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        World trashed = TestData.AddWorld(context, "owner", "Trashed world");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        var groups = Substitute.For<IGroupManager>();
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        await coordinator.SynchronizeAsync(async () =>
        {
            await coordinator.JoinAsync("reader", "reader", world.Id);
            await coordinator.JoinAsync("owner", "owner", world.Id);
            await coordinator.JoinAsync("owner", "owner", trashed.Id);
            return true;
        });
        context.WorldMembers.Remove(context.WorldMembers.Single(member => member.WorldId == world.Id && member.UserId == "reader"));
        trashed.DeletedOn = DateTime.UtcNow;
        await context.SaveChangesAsync();
        await coordinator.SynchronizeAsync(async () =>
        {
            await coordinator.ReconcileAsync((worldId, userId) => context.WorldMembers.AsNoTracking().AnyAsync(member =>
                member.WorldId == worldId && member.UserId == userId && member.World.DeletedOn == null));
            return true;
        });
        await groups.Received(1).RemoveFromGroupAsync("reader", $"world:{world.Id}", Arg.Any<CancellationToken>());
        await groups.Received(1).RemoveFromGroupAsync("owner", $"world:{trashed.Id}", Arg.Any<CancellationToken>());
        await groups.DidNotReceive().RemoveFromGroupAsync("owner", $"world:{world.Id}", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GroupRemovalFailurePreventsMembershipDeletion()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        var groups = Substitute.For<IGroupManager>();
        groups.RemoveFromGroupAsync("reader", $"world:{world.Id}", Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("group removal failed"));
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        await coordinator.SynchronizeAsync(async () => { await coordinator.JoinAsync("reader", "reader", world.Id); return true; });
        var user = TestData.CurrentUser("owner");
        var service = new WorldMembershipService(context, user, new WorldAccessService(context, user),
            new UpperInvariantLookupNormalizer(), coordinator);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveMemberAsync(world.Id, "reader"));
        context.ChangeTracker.Clear();
        Assert.True(await context.WorldMembers.AnyAsync(member => member.WorldId == world.Id && member.UserId == "reader"));
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorldTrashEvictsOnlyThatWorld(bool administrator)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        World other = TestData.AddWorld(context, "owner", "Other world");
        var groups = Substitute.For<IGroupManager>();
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        await coordinator.SynchronizeAsync(async () =>
        {
            await coordinator.JoinAsync("first", "owner", world.Id);
            await coordinator.JoinAsync("second", "reader", world.Id);
            await coordinator.JoinAsync("first", "owner", other.Id);
            return true;
        });
        if (administrator)
        {
            var service = new CoordinatedAdminWorldService(new AdminWorldService(context, TestData.CurrentUser("admin", true)), coordinator);
            Assert.True((await service.DeleteAsync(world.Id)).Succeeded);
        }
        else
        {
            var user = TestData.CurrentUser("owner");
            var service = new CoordinatedWorldService(new WorldService(context, user, new WorldAccessService(context, user)), coordinator);
            await service.DeleteAsync(world.Id);
        }
        await groups.Received(1).RemoveFromGroupAsync("first", $"world:{world.Id}", Arg.Any<CancellationToken>());
        await groups.Received(1).RemoveFromGroupAsync("second", $"world:{world.Id}", Arg.Any<CancellationToken>());
        await groups.DidNotReceive().RemoveFromGroupAsync("first", $"world:{other.Id}", Arg.Any<CancellationToken>());
        Assert.False(await context.Worlds.AnyAsync(item => item.Id == world.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LastWorldCannotBeDeletedOrEvicted(bool administrator)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        var groups = Substitute.For<IGroupManager>();
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        await coordinator.SynchronizeAsync(async () => { await coordinator.JoinAsync("owner", "owner", world.Id); return true; });
        if (administrator)
        {
            var service = new CoordinatedAdminWorldService(new AdminWorldService(context, TestData.CurrentUser("admin", true)), coordinator);
            Assert.False((await service.DeleteAsync(world.Id)).Succeeded);
        }
        else
        {
            var user = TestData.CurrentUser("owner");
            var service = new CoordinatedWorldService(new WorldService(context, user, new WorldAccessService(context, user)), coordinator);
            await Assert.ThrowsAsync<Scriptorium_Nova.Web.Common.Exceptions.InvalidWorldSettingsException>(() => service.DeleteAsync(world.Id));
        }
        await groups.DidNotReceive().RemoveFromGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        Assert.True(await context.Worlds.AnyAsync(item => item.Id == world.Id));
    }

    [Fact]
    public async Task WorldTrashRemovalFailureLeavesWorldActive()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddWorld(context, "owner", "Other world");
        var groups = Substitute.For<IGroupManager>();
        groups.RemoveFromGroupAsync("owner", $"world:{world.Id}", Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("group removal failed"));
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        await coordinator.SynchronizeAsync(async () => { await coordinator.JoinAsync("owner", "owner", world.Id); return true; });
        var user = TestData.CurrentUser("owner");
        var service = new CoordinatedWorldService(new WorldService(context, user, new WorldAccessService(context, user)), coordinator);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(world.Id));
        Assert.True(await context.Worlds.AnyAsync(item => item.Id == world.Id));
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
    }

    [Fact]
    public async Task JoinWaitsForMembershipRemovalAndRechecksAccess()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        var groups = Substitute.For<IGroupManager>();
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var coordinator = new WorldConnectionCoordinator(server);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task removal = coordinator.SynchronizeAsync(async () =>
        {
            entered.SetResult();
            await release.Task;
            context.WorldMembers.Remove(await context.WorldMembers.SingleAsync(member => member.WorldId == world.Id && member.UserId == "reader"));
            await context.SaveChangesAsync();
            return true;
        });
        await entered.Task;
        var reader = TestData.CurrentUser("reader");
        var caller = Substitute.For<HubCallerContext>();
        caller.ConnectionId.Returns("reader");
        var sessions = Substitute.For<IHubSessionValidator>();
        sessions.IsValidAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal?>()).Returns(true);
        var hub = new WorldCollaborationHub(new WorldAccessService(context, reader), reader, coordinator,
            sessions, Substitute.For<ILiveEntryWatchService>(), NullLogger<WorldCollaborationHub>.Instance) { Context = caller };
        Task join = hub.JoinWorld(world.Id);
        Assert.False(join.IsCompleted);
        release.SetResult();
        await Task.WhenAll(removal, join);
        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
