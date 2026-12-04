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

    public WorldMembershipService(ApplicationDbContext context, ICurrentUserService currentUser,
        IWorldAccessService worldAccess, ILookupNormalizer normalizer)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
        this.normalizer = normalizer;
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
        member.Role = role;
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RemoveMemberAsync(int worldId, string userId)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        World world = await RequireOwnerAsync(worldId);
        if (userId == world.OwnerId) return ServiceResult.Failure("The world owner cannot be removed.");
        WorldMember? member = await context.WorldMembers.SingleOrDefaultAsync(member => member.WorldId == worldId && member.UserId == userId);
        if (member == null) return ServiceResult.Failure("The member was not found.");
        if (member.Role == WorldRole.Owner) return ServiceResult.Failure("An owner cannot be removed here.");
        context.WorldMembers.Remove(member);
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

    private static bool IsMemberRole(WorldRole role) => role is WorldRole.Reader or WorldRole.Author;
}
