using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.WorldMembers;

namespace Scriptorium_Nova.Web.Services.Implementations;

public sealed class WorldMembershipService : IWorldMembershipService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;
    private readonly ILookupNormalizer normalizer;
    private readonly IWorldConnectionCoordinator connections;

    public WorldMembershipService(ApplicationDbContext context, ICurrentUserService currentUser,
        IWorldAccessService worldAccess, ILookupNormalizer normalizer, IWorldConnectionCoordinator connections)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
        this.normalizer = normalizer;
        this.connections = connections;
    }

    public async Task<WorldMembersViewModel> GetMembersAsync(int worldId)
    {
        World world = await RequireOwnerAsync(worldId);
        var members = await context.WorldMembers.AsNoTracking().Where(member => member.WorldId == worldId)
            .OrderBy(member => member.User.DisplayName)
            .Select(member => new WorldMemberItem(member.UserId, member.User.DisplayName, member.User.Email,
                member.Role, member.UserId == world.OwnerId))
            .ToListAsync();
        var invitations = await context.WorldInvitations.AsNoTracking().Where(invitation => invitation.WorldId == worldId)
            .OrderBy(invitation => invitation.CreatedOn)
            .Select(invitation => new WorldInvitationItem(invitation.Id, invitation.WorldId, invitation.World.Name,
                invitation.Recipient.DisplayName, invitation.Recipient.Email, invitation.Role))
            .ToListAsync();
        return new WorldMembersViewModel { WorldId = worldId, WorldName = world.Name, Members = members, Invitations = invitations };
    }

    public Task<List<WorldInvitationItem>> GetMyInvitationsAsync()
    {
        string userId = currentUser.GetRequiredUserId();
        return context.WorldInvitations.AsNoTracking().Where(invitation => invitation.RecipientId == userId)
            .OrderBy(invitation => invitation.CreatedOn)
            .Select(invitation => new WorldInvitationItem(invitation.Id, invitation.WorldId, invitation.World.Name,
                invitation.Recipient.DisplayName, invitation.Recipient.Email, invitation.Role))
            .ToListAsync();
    }

    public async Task<ServiceResult> InviteAsync(int worldId, string email, WorldRole role)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await RequireOwnerAsync(worldId);
        if (!IsMemberRole(role)) return ServiceResult.Failure("Choose Reader or Author.");
        if (string.IsNullOrWhiteSpace(email)) return ServiceResult.Failure("Enter an email address.");
        string? normalized = normalizer.NormalizeEmail(email.Trim());
        ApplicationUser? recipient = await context.Users.SingleOrDefaultAsync(user => user.NormalizedEmail == normalized);
        if (recipient == null) return ServiceResult.Failure("No account was found with that email address.");
        if (await context.WorldMembers.AnyAsync(member => member.WorldId == worldId && member.UserId == recipient.Id))
            return ServiceResult.Failure("This account is already a member of this world.");
        if (await context.WorldInvitations.AnyAsync(invitation => invitation.WorldId == worldId && invitation.RecipientId == recipient.Id))
            return ServiceResult.Failure("This account already has a pending invitation.");
        context.WorldInvitations.Add(new WorldInvitation { WorldId = worldId, RecipientId = recipient.Id, Role = role });
        context.Notifications.Add(new Notification { RecipientId = recipient.Id, WorldId = worldId, Kind = NotificationKind.InvitationReceived });
        Record(worldId, "invitation.created", recipient.Id, role.ToString());
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ChangeRoleAsync(int worldId, string userId, WorldRole role)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        World world = await RequireOwnerAsync(worldId);
        if (!IsMemberRole(role)) return ServiceResult.Failure("Choose Reader or Author.");
        if (userId == world.OwnerId) return ServiceResult.Failure("The world owner's role cannot be changed.");
        WorldMember? member = await context.WorldMembers.SingleOrDefaultAsync(member => member.WorldId == worldId && member.UserId == userId);
        if (member == null) return ServiceResult.Failure("The member was not found.");
        if (member.Role == WorldRole.Owner) return ServiceResult.Failure("An owner cannot be changed here.");
        if (member.Role != role)
        {
            Record(worldId, "member.role_changed", userId, $"{member.Role} -> {role}");
            member.Role = role;
        }
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    public Task<ServiceResult> RemoveMemberAsync(int worldId, string userId) =>
        connections.SynchronizeAsync(() => RemoveMemberCoreAsync(worldId, userId));

    private async Task<ServiceResult> RemoveMemberCoreAsync(int worldId, string userId)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        World world = await RequireOwnerAsync(worldId);
        if (userId == world.OwnerId) return ServiceResult.Failure("The world owner cannot be removed.");
        WorldMember? member = await context.WorldMembers.SingleOrDefaultAsync(member => member.WorldId == worldId && member.UserId == userId);
        if (member == null) return ServiceResult.Failure("The member was not found.");
        if (member.Role == WorldRole.Owner) return ServiceResult.Failure("An owner cannot be removed here.");
        await connections.RemoveMemberAsync(worldId, userId);
        context.WorldMembers.Remove(member);
        Record(worldId, "member.removed", userId, member.Role.ToString());
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> TransferOwnershipAsync(int worldId, string userId)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        World authorized = await RequireOwnerAsync(worldId);
        string ownerId = currentUser.GetRequiredUserId();
        if (userId == ownerId) return ServiceResult.Failure("Choose another member.");
        WorldMember? target = await context.WorldMembers.SingleOrDefaultAsync(member =>
            member.WorldId == worldId && member.UserId == userId);
        if (target == null || !IsMemberRole(target.Role))
            return ServiceResult.Failure("Choose an existing reader or author.");
        List<WorldMember> owners = await context.WorldMembers.Where(member =>
            member.WorldId == worldId && member.Role == WorldRole.Owner).ToListAsync();
        if (owners.Count != 1 || owners[0].UserId != ownerId)
            return ServiceResult.Failure("The world's ownership is inconsistent; contact an administrator.");
        if (!await context.Worlds.AnyAsync(world => world.OwnerId == ownerId && world.Id != worldId))
            return ServiceResult.Failure("You must own another world before transferring your last one.");

        World world = await context.Worlds.SingleAsync(item => item.Id == authorized.Id);
        owners[0].Role = WorldRole.Author;
        target.Role = WorldRole.Owner;
        world.OwnerId = userId;
        Record(worldId, "ownership.transferred", userId, "Previous owner became Author");
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RevokeAsync(int worldId, int invitationId)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await RequireOwnerAsync(worldId);
        WorldInvitation? invitation = await context.WorldInvitations.SingleOrDefaultAsync(item => item.WorldId == worldId && item.Id == invitationId);
        if (invitation == null) return ServiceResult.Failure("The invitation was not found.");
        context.WorldInvitations.Remove(invitation);
        Record(worldId, "invitation.revoked", invitation.RecipientId, invitation.Role.ToString());
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RespondAsync(int invitationId, bool accept)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        string userId = currentUser.GetRequiredUserId();
        WorldInvitation? invitation = await context.WorldInvitations.SingleOrDefaultAsync(item => item.Id == invitationId && item.RecipientId == userId);
        if (invitation == null) return ServiceResult.Failure("The invitation was not found.");
        if (accept)
        {
            if (!IsMemberRole(invitation.Role)) return ServiceResult.Failure("The invitation has an invalid role.");
            if (await context.WorldMembers.AnyAsync(member => member.WorldId == invitation.WorldId && member.UserId == userId))
                return ServiceResult.Failure("You are already a member of this world.");
            context.WorldMembers.Add(new WorldMember { WorldId = invitation.WorldId, UserId = userId, Role = invitation.Role });
        }
        context.WorldInvitations.Remove(invitation);
        string ownerId = await context.Worlds.Where(world => world.Id == invitation.WorldId).Select(world => world.OwnerId).SingleAsync();
        context.Notifications.Add(new Notification
        {
            RecipientId = ownerId,
            WorldId = invitation.WorldId,
            Kind = accept ? NotificationKind.InvitationAccepted : NotificationKind.InvitationDeclined
        });
        Record(invitation.WorldId, accept ? "invitation.accepted" : "invitation.declined", userId, invitation.Role.ToString());
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    private async Task<World> RequireOwnerAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
        World world = await context.Worlds.AsNoTracking().SingleOrDefaultAsync(item => item.Id == worldId)
            ?? throw new NotFoundException("The world was not found.");
        if (world.OwnerId != currentUser.GetRequiredUserId())
            throw new ForbiddenException("Only the world owner can manage members.");
        return world;
    }

    private void Record(int worldId, string action, string subjectUserId, string detail) =>
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = worldId,
            ActorId = currentUser.GetRequiredUserId(),
            SubjectUserId = subjectUserId,
            Action = action,
            Detail = detail
        });

    private static bool IsMemberRole(WorldRole role) => role is WorldRole.Reader or WorldRole.Author;
}
