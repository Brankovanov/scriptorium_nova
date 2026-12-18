using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;

namespace ScriptoriumNova.Tests.Controllers;

public class EntryPreviewControllerTests
{
    private readonly IContentPreviewService previewService = Substitute.For<IContentPreviewService>();

    [Fact]
    public void PreviewRoute_RequiresAuthenticationAndAntiforgery()
    {
        Type controllerType = typeof(EntryPreviewController);
        Assert.NotNull(controllerType.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal("worlds/{worldId:int}/entries/preview", controllerType.GetCustomAttribute<RouteAttribute>()!.Template);

        MethodInfo action = controllerType.GetMethod(nameof(EntryPreviewController.Preview))!;
        Assert.NotNull(action.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(action.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(action.GetParameters()[0].GetCustomAttribute<FromRouteAttribute>());
        Assert.NotNull(action.GetParameters()[1].GetCustomAttribute<FromFormAttribute>());
    }

    [Fact]
    public async Task Preview_ReturnsSanitizedHtmlAsHtmlContent()
    {
        previewService.RenderPreviewAsync(12, "**preview**").Returns(Task.FromResult("<p><strong>preview</strong></p>"));
        EntryPreviewController controller = new(previewService);

        ContentResult result = Assert.IsType<ContentResult>(await controller.Preview(
            12,
            new EntryPreviewRequestViewModel { Details = "**preview**" }));

        Assert.Equal("<p><strong>preview</strong></p>", result.Content);
        Assert.Equal("text/html; charset=utf-8", result.ContentType);
        await previewService.Received(1).RenderPreviewAsync(12, "**preview**");
    }

    [Fact]
    public async Task Preview_InvalidModelReturnsBadRequestWithoutRendering()
    {
        EntryPreviewController controller = new(previewService);
        controller.ModelState.AddModelError(nameof(EntryPreviewRequestViewModel.Details), "Details are too long.");

        Assert.IsType<BadRequestObjectResult>(await controller.Preview(
            12,
            new EntryPreviewRequestViewModel { Details = "too long" }));
        await previewService.DidNotReceive().RenderPreviewAsync(Arg.Any<int>(), Arg.Any<string?>());
    }
}
