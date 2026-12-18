using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Hubs;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldMembershipServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    private static WorldMembershipService Service(ApplicationDbContext context, string id)
    {
        var user = TestData.CurrentUser(id);
        var hub = Substitute.For<IHubContext<WorldCollaborationHub>>();
        hub.Groups.Returns(Substitute.For<IGroupManager>());
        return new WorldMembershipService(context, user, new WorldAccessService(context, user), new UpperInvariantLookupNormalizer(), new WorldConnectionCoordinator(hub));
    }

    private static World Setup(ApplicationDbContext context)
    {
        World world = TestData.AddUserWithWorld(context, "owner");
        ApplicationUser recipient = TestData.AddUser(context, "recipient");
        recipient.NormalizedEmail = "RECIPIENT@TEST.LOCAL";
        TestData.AddUser(context, "outsider");
        context.SaveChanges();
        return world;
    }

    [Fact]
    public async Task InvitationLifecycle_GrantsUpdatesAndRemovesAccess()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        var owner = Service(context, "owner");
        var recipient = Service(context, "recipient");
        Assert.True((await owner.InviteAsync(world.Id, " Recipient@test.local ", WorldRole.Reader)).Succeeded);
        Assert.Equal(NotificationKind.InvitationReceived, Assert.Single(await new NotificationService(context, TestData.CurrentUser("recipient")).GetMineAsync()).Kind);
        var invitation = Assert.Single(await recipient.GetMyInvitationsAsync());
        Assert.False((await Service(context, "outsider").RespondAsync(invitation.Id, true)).Succeeded);
        Assert.True((await recipient.RespondAsync(invitation.Id, true)).Succeeded);
        Assert.Empty(await recipient.GetMyInvitationsAsync());
        Assert.Equal(NotificationKind.InvitationAccepted, Assert.Single(await new NotificationService(context, TestData.CurrentUser("owner")).GetMineAsync()).Kind);
        Assert.Equal(WorldRole.Reader, (await context.WorldMembers.SingleAsync(m => m.WorldId == world.Id && m.UserId == "recipient")).Role);
        Assert.True((await owner.ChangeRoleAsync(world.Id, "recipient", WorldRole.Author)).Succeeded);
        Assert.Equal(WorldRole.Author, (await context.WorldMembers.SingleAsync(m => m.WorldId == world.Id && m.UserId == "recipient")).Role);
        Assert.True((await owner.RemoveMemberAsync(world.Id, "recipient")).Succeeded);
        Assert.False(await context.WorldMembers.AnyAsync(m => m.WorldId == world.Id && m.UserId == "recipient"));
        var log = await context.ActivityLogEntries.OrderBy(entry => entry.Id).ToListAsync();
        Assert.Equal(new[] { "invitation.created", "invitation.accepted", "member.role_changed", "member.removed" }, log.Select(entry => entry.Action));
        Assert.All(log, entry => Assert.Equal(world.Id, entry.WorldId));
        Assert.Equal("recipient", log[1].ActorId);
        Assert.Equal("Reader -> Author", log[2].Detail);
    }

    [Fact]
    public async Task Invitations_CanBeDeclinedRevokedAndReissued()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        var owner = Service(context, "owner");
        var recipient = Service(context, "recipient");
        Assert.True((await owner.InviteAsync(world.Id, "recipient@test.local", WorldRole.Author)).Succeeded);
        Assert.False((await owner.InviteAsync(world.Id, "recipient@test.local", WorldRole.Reader)).Succeeded);
        int first = Assert.Single(await recipient.GetMyInvitationsAsync()).Id;
        Assert.True((await recipient.RespondAsync(first, false)).Succeeded);
        Assert.Equal(NotificationKind.InvitationDeclined, Assert.Single(await new NotificationService(context, TestData.CurrentUser("owner")).GetMineAsync()).Kind);
        Assert.True((await owner.InviteAsync(world.Id, "recipient@test.local", WorldRole.Reader)).Succeeded);
        int second = Assert.Single(await recipient.GetMyInvitationsAsync()).Id;
        Assert.True((await owner.RevokeAsync(world.Id, second)).Succeeded);
        Assert.False((await recipient.RespondAsync(second, true)).Succeeded);
        Assert.Empty(await recipient.GetMyInvitationsAsync());
        Assert.Equal(new[] { "invitation.created", "invitation.declined", "invitation.created", "invitation.revoked" },
            await context.ActivityLogEntries.OrderBy(entry => entry.Id).Select(entry => entry.Action).ToListAsync());
    }

    [Fact]
    public async Task InvitationNotificationFailureRollsBackInvitationAndAudit()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_notification BEFORE INSERT ON Notifications BEGIN SELECT RAISE(ABORT, 'notification rejected'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => Service(context, "owner").InviteAsync(world.Id, "recipient@test.local", WorldRole.Reader));
        context.ChangeTracker.Clear();
        Assert.Empty(await context.WorldInvitations.ToListAsync());
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
        Assert.Empty(await context.Notifications.ToListAsync());
    }

    [Fact]
    public async Task OwnerAndRoleRules_AreEnforced()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        var owner = Service(context, "owner");
        Assert.False((await owner.InviteAsync(world.Id, "recipient@test.local", WorldRole.Owner)).Succeeded);
        Assert.False((await owner.InviteAsync(world.Id, "recipient@test.local", (WorldRole)99)).Succeeded);
        Assert.False((await owner.ChangeRoleAsync(world.Id, "owner", WorldRole.Reader)).Succeeded);
        Assert.False((await owner.RemoveMemberAsync(world.Id, "owner")).Succeeded);
        TestData.AddMember(context, world.Id, "recipient", WorldRole.Author);
        Assert.False((await owner.ChangeRoleAsync(world.Id, "recipient", WorldRole.Owner)).Succeeded);
        await Assert.ThrowsAsync<ForbiddenException>(() => Service(context, "recipient").GetMembersAsync(world.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => Service(context, "recipient").InviteAsync(world.Id, "outsider@test.local", WorldRole.Reader));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(context, "outsider").RemoveMemberAsync(world.Id, "recipient"));
    }

    [Fact]
    public async Task TransferOwnership_ChangesOwnerAtomicallyAndKeepsFormerOwnerAsAuthor()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        TestData.AddWorld(context, "owner", "Another owned world");
        TestData.AddMember(context, world.Id, "recipient", WorldRole.Reader);

        Assert.True((await Service(context, "owner").TransferOwnershipAsync(world.Id, "recipient")).Succeeded);
        context.ChangeTracker.Clear();
        Assert.Equal("recipient", (await context.Worlds.SingleAsync(item => item.Id == world.Id)).OwnerId);
        List<WorldMember> members = await context.WorldMembers.Where(item => item.WorldId == world.Id).ToListAsync();
        Assert.Equal("recipient", Assert.Single(members, item => item.Role == WorldRole.Owner).UserId);
        Assert.Equal(WorldRole.Author, members.Single(item => item.UserId == "owner").Role);
        var log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal("ownership.transferred", log.Action);
        Assert.Equal("owner", log.ActorId);
        Assert.Equal("recipient", log.SubjectUserId);
        await Assert.ThrowsAsync<ForbiddenException>(() => Service(context, "owner").GetMembersAsync(world.Id));
        Assert.NotNull(await Service(context, "recipient").GetMembersAsync(world.Id));
    }

    [Fact]
    public async Task TransferOwnership_RejectsLastWorldInvalidTargetsAndNonOwners()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        TestData.AddMember(context, world.Id, "recipient", WorldRole.Author);
        Assert.False((await Service(context, "owner").TransferOwnershipAsync(world.Id, "recipient")).Succeeded);
        TestData.AddWorld(context, "owner", "Another owned world");
        Assert.False((await Service(context, "owner").TransferOwnershipAsync(world.Id, "outsider")).Succeeded);
        Assert.False((await Service(context, "owner").TransferOwnershipAsync(world.Id, "owner")).Succeeded);
        await Assert.ThrowsAsync<ForbiddenException>(() => Service(context, "recipient").TransferOwnershipAsync(world.Id, "recipient"));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(context, "outsider").TransferOwnershipAsync(world.Id, "recipient"));
        context.ChangeTracker.Clear();
        Assert.Equal("owner", (await context.Worlds.SingleAsync(item => item.Id == world.Id)).OwnerId);
        Assert.Equal("owner", (await context.WorldMembers.SingleAsync(member => member.WorldId == world.Id && member.Role == WorldRole.Owner)).UserId);
    }

    [Fact]
    public async Task TransferOwnership_RejectsInconsistentOwnerMembershipWithoutChanges()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        TestData.AddWorld(context, "owner", "Another owned world");
        TestData.AddMember(context, world.Id, "recipient", WorldRole.Author);
        TestData.AddMember(context, world.Id, "outsider", WorldRole.Owner);

        Assert.False((await Service(context, "owner").TransferOwnershipAsync(world.Id, "recipient")).Succeeded);
        context.ChangeTracker.Clear();
        Assert.Equal("owner", (await context.Worlds.SingleAsync(item => item.Id == world.Id)).OwnerId);
        Assert.Equal(WorldRole.Author, (await context.WorldMembers.SingleAsync(member => member.WorldId == world.Id && member.UserId == "recipient")).Role);
        Assert.Equal(2, await context.WorldMembers.CountAsync(member => member.WorldId == world.Id && member.Role == WorldRole.Owner));
    }

    [Fact]
    public async Task TransferOwnership_SaveFailureRollsBackEveryChange()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        TestData.AddWorld(context, "owner", "Another owned world");
        TestData.AddMember(context, world.Id, "recipient", WorldRole.Reader);
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_transfer BEFORE UPDATE OF OwnerId ON Worlds BEGIN SELECT RAISE(ABORT, 'transfer rejected'); END;");

        await Assert.ThrowsAsync<DbUpdateException>(() => Service(context, "owner").TransferOwnershipAsync(world.Id, "recipient"));
        context.ChangeTracker.Clear();
        Assert.Equal("owner", (await context.Worlds.SingleAsync(item => item.Id == world.Id)).OwnerId);
        Assert.Equal(WorldRole.Owner, (await context.WorldMembers.SingleAsync(item => item.WorldId == world.Id && item.UserId == "owner")).Role);
        Assert.Equal(WorldRole.Reader, (await context.WorldMembers.SingleAsync(item => item.WorldId == world.Id && item.UserId == "recipient")).Role);
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
    }

    [Fact]
    public async Task AuditWriteFailure_RollsBackInvitation()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_audit BEFORE INSERT ON ActivityLogEntries BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => Service(context, "owner").InviteAsync(world.Id, "recipient@test.local", WorldRole.Reader));
        context.ChangeTracker.Clear();
        Assert.Empty(await context.WorldInvitations.ToListAsync());
        Assert.Empty(await context.ActivityLogEntries.ToListAsync());
    }

    [Fact]
    public async Task Database_RejectsDuplicateInvitation()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        context.WorldInvitations.Add(new WorldInvitation { WorldId = world.Id, RecipientId = "recipient", Role = WorldRole.Reader });
        await context.SaveChangesAsync();
        context.WorldInvitations.Add(new WorldInvitation { WorldId = world.Id, RecipientId = "recipient", Role = WorldRole.Author });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_RejectsOwnerInvitation()
    {
        await using var context = factory.CreateContext();
        World world = Setup(context);
        context.WorldInvitations.Add(new WorldInvitation { WorldId = world.Id, RecipientId = "recipient", Role = WorldRole.Owner });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }
}
