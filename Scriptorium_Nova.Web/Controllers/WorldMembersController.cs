using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.WorldMembers;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Worlds/{worldId:int}/Members")]
public sealed class WorldMembersController : Controller
{
    private readonly IWorldMembershipService memberships;

    public WorldMembersController(IWorldMembershipService memberships) => this.memberships = memberships;

    [HttpGet("")]
    public async Task<IActionResult> Index([FromRoute] int worldId) => View(await memberships.GetMembersAsync(worldId));

    [HttpPost("Invite")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite([FromRoute] int worldId, [Bind(Prefix = "Invitation")] InviteWorldMemberViewModel invitation)
    {
        WorldMembersViewModel model = await memberships.GetMembersAsync(worldId);
        if (ModelState.IsValid)
        {
            ServiceResult result = await memberships.InviteAsync(worldId, invitation.Email, invitation.Role!.Value);
            if (result.Succeeded)
            {
                TempData["Success"] = "Invitation created. The recipient can accept it from their invitations page.";
                return RedirectToAction(nameof(Index), new { worldId });
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        model.Invitation = invitation;
        return View(nameof(Index), model);
    }

    [HttpPost("Role")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Role([FromRoute] int worldId, string userId, WorldRole role)
    {
        ServiceResult result = await memberships.ChangeRoleAsync(worldId, userId, role);
        SetResult(result, "Member role updated.");
        return RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpGet("Remove")]
    public async Task<IActionResult> Remove([FromRoute] int worldId, string userId)
    {
        WorldMembersViewModel model = await memberships.GetMembersAsync(worldId);
        WorldMemberItem? member = model.Members.SingleOrDefault(item => item.UserId == userId && !item.IsOwner);
        if (member == null) return NotFound();
        return View(new RemoveWorldMemberViewModel(worldId, model.WorldName, member.UserId, member.DisplayName));
    }

    [HttpPost("Remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveConfirmed([FromRoute] int worldId, string userId)
    {
        ServiceResult result = await memberships.RemoveMemberAsync(worldId, userId);
        SetResult(result, "Member removed.");
        return RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpGet("Transfer")]
    public async Task<IActionResult> Transfer([FromRoute] int worldId, string userId)
    {
        WorldMembersViewModel model = await memberships.GetMembersAsync(worldId);
        WorldMemberItem? member = model.Members.SingleOrDefault(item => item.UserId == userId && !item.IsOwner);
        if (member == null) return NotFound();
        return View(new TransferWorldOwnershipViewModel(worldId, model.WorldName, member.UserId, member.DisplayName));
    }

    [HttpPost("Transfer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TransferConfirmed([FromRoute] int worldId, string userId)
    {
        ServiceResult result = await memberships.TransferOwnershipAsync(worldId, userId);
        SetResult(result, "Ownership transferred. You remain an author.");
        return result.Succeeded
            ? RedirectToAction("Details", "Worlds", new { id = worldId })
            : RedirectToAction(nameof(Index), new { worldId });
    }

    [HttpPost("Revoke")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revoke([FromRoute] int worldId, int invitationId)
    {
        ServiceResult result = await memberships.RevokeAsync(worldId, invitationId);
        SetResult(result, "Invitation revoked.");
        return RedirectToAction(nameof(Index), new { worldId });
    }

    private void SetResult(ServiceResult result, string success) =>
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? success : result.Error;
}
