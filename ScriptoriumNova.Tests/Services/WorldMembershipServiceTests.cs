using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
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
        return new WorldMembershipService(context, user, new WorldAccessService(context, user), new UpperInvariantLookupNormalizer());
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
        var invitation = Assert.Single(await recipient.GetMyInvitationsAsync());
        Assert.False((await Service(context, "outsider").RespondAsync(invitation.Id, true)).Succeeded);
        Assert.True((await recipient.RespondAsync(invitation.Id, true)).Succeeded);
        Assert.Empty(await recipient.GetMyInvitationsAsync());
        Assert.Equal(WorldRole.Reader, (await context.WorldMembers.SingleAsync(m => m.WorldId == world.Id && m.UserId == "recipient")).Role);
        Assert.True((await owner.ChangeRoleAsync(world.Id, "recipient", WorldRole.Author)).Succeeded);
        Assert.Equal(WorldRole.Author, (await context.WorldMembers.SingleAsync(m => m.WorldId == world.Id && m.UserId == "recipient")).Role);
        Assert.True((await owner.RemoveMemberAsync(world.Id, "recipient")).Succeeded);
        Assert.False(await context.WorldMembers.AnyAsync(m => m.WorldId == world.Id && m.UserId == "recipient"));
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
        Assert.True((await owner.InviteAsync(world.Id, "recipient@test.local", WorldRole.Reader)).Succeeded);
        int second = Assert.Single(await recipient.GetMyInvitationsAsync()).Id;
        Assert.True((await owner.RevokeAsync(world.Id, second)).Succeeded);
        Assert.False((await recipient.RespondAsync(second, true)).Succeeded);
        Assert.Empty(await recipient.GetMyInvitationsAsync());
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
