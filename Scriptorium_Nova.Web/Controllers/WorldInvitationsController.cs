using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
[Route("Invitations")]
public sealed class WorldInvitationsController : Controller
{
    private readonly IWorldMembershipService memberships;

    public WorldInvitationsController(IWorldMembershipService memberships) => this.memberships = memberships;

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await memberships.GetMyInvitationsAsync());

    [HttpPost("{id:int}/Accept")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept([FromRoute] int id) => await Respond(id, true);

    [HttpPost("{id:int}/Decline")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline([FromRoute] int id) => await Respond(id, false);

    private async Task<IActionResult> Respond(int id, bool accept)
    {
        ServiceResult result = await memberships.RespondAsync(id, accept);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (accept ? "Invitation accepted. The world is now available in My worlds." : "Invitation declined.")
            : result.Error;
        return RedirectToAction(nameof(Index));
    }
}
