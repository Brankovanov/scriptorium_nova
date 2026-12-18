using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Comments;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
public class CommentsController : Controller
{
    private readonly ICommentService comments;
    private readonly IEntryService entries;
    private readonly IContentRenderingService contentRendering;
    private readonly IRelationshipService relationships;

    public CommentsController(ICommentService comments, IEntryService entries,
        IContentRenderingService contentRendering, IRelationshipService relationships)
    {
        this.comments = comments;
        this.entries = entries;
        this.contentRendering = contentRendering;
        this.relationships = relationships;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add([Bind(Prefix = "NewComment")] CommentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            EntryDetailsViewModel? details = await entries.GetDetailsAsync(model.EntryId);
            if (details == null)
            {
                return NotFound();
            }

            details.NewComment = model;
            details.RenderedDetails = await contentRendering.RenderAsync(details.WorldId, details.Details);
            details.Relationships = await relationships.GetForEntryAsync(model.EntryId);
            if (details.CanEdit)
            {
                details.RelationshipOptions = await relationships.GetAddOptionsAsync(model.EntryId);
            }

            return View("~/Views/Entries/Details.cshtml", details);
        }

        await comments.AddAsync(model);
        return RedirectToAction("Details", "Entries", new { id = model.EntryId }, "comments");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        int? entryId = await comments.DeleteAsync(id);
        return entryId == null
            ? NotFound()
            : RedirectToAction("Details", "Entries", new { id = entryId.Value }, "comments");
    }
}
