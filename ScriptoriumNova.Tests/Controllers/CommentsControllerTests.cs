using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Comments;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace ScriptoriumNova.Tests.Controllers;

public class CommentsControllerTests
{
    private readonly ICommentService comments = Substitute.For<ICommentService>();
    private readonly IEntryService entries = Substitute.For<IEntryService>();
    private readonly IContentRenderingService rendering = Substitute.For<IContentRenderingService>();
    private readonly IRelationshipService relationships = Substitute.For<IRelationshipService>();

    [Fact]
    public async Task ValidCommentRedirectsToEntry()
    {
        CommentsController controller = new(comments, entries, rendering, relationships);
        CommentFormViewModel form = new() { EntryId = 5, Text = "Comment" };
        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.Add(form));
        Assert.Equal("Details", result.ActionName);
        Assert.Equal("comments", result.Fragment);
        await comments.Received(1).AddAsync(form);
    }

    [Fact]
    public async Task InvalidCommentKeepsInputAndRepopulatesEntryDetails()
    {
        CommentsController controller = new(comments, entries, rendering, relationships);
        controller.ModelState.AddModelError("NewComment.Text", "Required");
        CommentFormViewModel form = new() { EntryId = 5, Text = "" };
        EntryDetailsViewModel details = new() { Id = 5, WorldId = 2, Details = "Details", CanEdit = true };
        entries.GetDetailsAsync(5).Returns(details);
        rendering.RenderAsync(2, "Details").Returns("Rendered");
        relationships.GetForEntryAsync(5).Returns(Array.Empty<EntryRelationshipViewModel>());
        relationships.GetAddOptionsAsync(5).Returns(Array.Empty<EntryRelationshipTypeOptionViewModel>());
        ViewResult result = Assert.IsType<ViewResult>(await controller.Add(form));
        Assert.Equal("~/Views/Entries/Details.cshtml", result.ViewName);
        Assert.Same(form, details.NewComment);
        Assert.Equal("Rendered", details.RenderedDetails);
        await relationships.Received(1).GetAddOptionsAsync(5);
        await comments.DidNotReceive().AddAsync(Arg.Any<CommentFormViewModel>());
    }

    [Fact]
    public async Task DeleteOfUnavailableCommentReturnsNotFound()
    {
        CommentsController controller = new(comments, entries, rendering, relationships);
        comments.DeleteAsync(5).Returns((int?)null);
        Assert.IsType<NotFoundResult>(await controller.Delete(5));
    }
}
