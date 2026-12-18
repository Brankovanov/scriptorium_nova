using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Publishing;

namespace ScriptoriumNova.Tests.Controllers;

public sealed class PublicApiControllerTests
{
    [Fact]
    public async Task World_AppliesCORSOnlyWhenConfiguredOriginIsAllowed()
    {
        IPublishingService publishing = Substitute.For<IPublishingService>();
        publishing.GetWorldAsync("shared", "share-token")
            .Returns(new PublicWorldDetailsDto { Slug = "shared", Visibility = WorldVisibility.Unlisted });
        publishing.IsOriginAllowedAsync("shared", "share-token", "https://reader.example")
            .Returns(true);
        PublicApiController controller = CreateController(publishing, "https://reader.example");

        IActionResult result = await controller.World("shared", "share-token");

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("https://reader.example", controller.Response.Headers["Access-Control-Allow-Origin"]);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl);
        Assert.Equal("noindex, nofollow", controller.Response.Headers["X-Robots-Tag"]);
    }

    [Fact]
    public async Task World_DoesNotReflectDisallowedOrigin()
    {
        IPublishingService publishing = Substitute.For<IPublishingService>();
        publishing.GetWorldAsync("public", null)
            .Returns(new PublicWorldDetailsDto { Slug = "public", Visibility = WorldVisibility.Public });
        publishing.IsOriginAllowedAsync("public", null, "https://attacker.example")
            .Returns(false);
        PublicApiController controller = CreateController(publishing, "https://attacker.example");

        IActionResult result = await controller.World("public", null);

        Assert.IsType<OkObjectResult>(result);
        Assert.False(controller.Response.Headers.ContainsKey("Access-Control-Allow-Origin"));
        Assert.Equal("public, max-age=60", controller.Response.Headers.CacheControl);
    }

    [Fact]
    public async Task World_ReturnsNotFoundForUnavailableSlugOrToken()
    {
        IPublishingService publishing = Substitute.For<IPublishingService>();
        publishing.GetWorldAsync("private", "bad-token").Returns((PublicWorldDetailsDto?)null);
        PublicApiController controller = CreateController(publishing, "https://reader.example");

        IActionResult result = await controller.World("private", "bad-token");

        Assert.IsType<NotFoundResult>(result);
        Assert.False(controller.Response.Headers.ContainsKey("Access-Control-Allow-Origin"));
    }

    private static PublicApiController CreateController(IPublishingService publishing, string origin)
    {
        PublicApiController controller = new(publishing);
        DefaultHttpContext httpContext = new();
        httpContext.Request.Headers.Origin = origin;
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }
}
