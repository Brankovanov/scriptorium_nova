using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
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

public sealed class WorldCollaborationHubTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    [Theory]
    [InlineData("owner", WorldRole.Owner)]
    [InlineData("author", WorldRole.Author)]
    [InlineData("reader", WorldRole.Reader)]
    public async Task JoinWorld_AddsOnlyCurrentMembers(string userId, WorldRole role)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        if (role != WorldRole.Owner)
        {
            TestData.AddUser(context, userId);
            TestData.AddMember(context, world.Id, userId, role);
        }
        var groups = Substitute.For<IGroupManager>();
        var hub = CreateHub(context, userId, groups);

        await hub.JoinWorld(world.Id);

        await groups.Received(1).AddToGroupAsync("connection", $"world:{world.Id}", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinWorld_NonMemberMissingAndTrashedWorldsDoNotJoin()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "outsider");
        var groups = Substitute.For<IGroupManager>();
        var outsider = CreateHub(context, "outsider", groups);
        await outsider.JoinWorld(world.Id);
        await outsider.JoinWorld(world.Id + 1000);
        world.DeletedOn = DateTime.UtcNow;
        await context.SaveChangesAsync();
        await CreateHub(context, "owner", groups).JoinWorld(world.Id);

        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinWorld_RejectsMemberAfterRemoval()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        var groups = Substitute.For<IGroupManager>();
        var hub = CreateHub(context, "reader", groups);
        await hub.JoinWorld(world.Id);
        context.WorldMembers.Remove(context.WorldMembers.Single(member => member.WorldId == world.Id && member.UserId == "reader"));
        await context.SaveChangesAsync();

        await hub.JoinWorld(world.Id);

        await groups.Received(1).AddToGroupAsync("connection", $"world:{world.Id}", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LeaveWorld_RemovesOnlyTheCallingConnection()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        var groups = Substitute.For<IGroupManager>();
        var hub = CreateHub(context, "owner", groups);

        await hub.LeaveWorld(42);

        await groups.Received(1).RemoveFromGroupAsync("connection", "world:42", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InvalidSessionIsAbortedOnConnectAndCannotJoin()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        var groups = Substitute.For<IGroupManager>();
        var caller = Substitute.For<HubCallerContext>();
        caller.ConnectionId.Returns("connection");
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var sessions = Substitute.For<IHubSessionValidator>();
        sessions.IsValidAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal?>()).Returns(false);
        var user = TestData.CurrentUser("owner");
        var hub = new WorldCollaborationHub(new WorldAccessService(context, user), user,
            new WorldConnectionCoordinator(server), sessions, Substitute.For<ILiveEntryWatchService>(), NullLogger<WorldCollaborationHub>.Instance)
        {
            Context = caller
        };

        await hub.OnConnectedAsync();
        await hub.JoinWorld(world.Id);

        caller.Received(2).Abort();
        await groups.DidNotReceive().AddToGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Hub_RequiresAuthentication() =>
        Assert.NotEmpty(typeof(WorldCollaborationHub).GetCustomAttributes(typeof(AuthorizeAttribute), true));

    private static WorldCollaborationHub CreateHub(ApplicationDbContext context, string userId, IGroupManager groups)
    {
        var hubContext = Substitute.For<HubCallerContext>();
        hubContext.ConnectionId.Returns("connection");
        var server = Substitute.For<IHubContext<WorldCollaborationHub>>();
        server.Groups.Returns(groups);
        var currentUser = TestData.CurrentUser(userId);
        var sessions = Substitute.For<IHubSessionValidator>();
        sessions.IsValidAsync(Arg.Any<System.Security.Claims.ClaimsPrincipal?>()).Returns(true);
        return new WorldCollaborationHub(new WorldAccessService(context, currentUser), currentUser,
            new WorldConnectionCoordinator(server), sessions, Substitute.For<ILiveEntryWatchService>(), NullLogger<WorldCollaborationHub>.Instance)
        {
            Context = hubContext,
            Groups = groups
        };
    }
}
