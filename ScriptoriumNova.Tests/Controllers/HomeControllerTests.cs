using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using System.Security.Claims;
using Scriptorium_Nova.Web.ViewModels.Home;

namespace ScriptoriumNova.Tests.Controllers;

public class HomeControllerTests
{
    private static HomeController CreateController() => new(
        Substitute.For<IEntryService>(),
        Substitute.For<IEntryTypeService>())
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    [Theory]
    [InlineData(400, "BadRequest")]
    [InlineData(404, "NotFound")]
    [InlineData(403, "Forbidden")]
    [InlineData(500, "Error")]
    public void HttpStatus_ReturnsMatchingView(int code, string expectedView)
    {
        HomeController controller = CreateController();

        ViewResult result = Assert.IsType<ViewResult>(controller.HttpStatus(code));

        Assert.Equal(expectedView, result.ViewName);
    }

    [Fact]
    public void AccessDenied_ReturnsForbiddenViewWith403Status()
    {
        HomeController controller = CreateController();

        ViewResult result = Assert.IsType<ViewResult>(controller.AccessDenied());

        Assert.Equal("Forbidden", result.ViewName);
        Assert.Equal(StatusCodes.Status403Forbidden, controller.Response.StatusCode);
    }

    [Fact]
    public async Task Index_Anonymous_ReturnsEmptyModelWithoutLoadingData()
    {
        IEntryService entryService = Substitute.For<IEntryService>();
        IEntryTypeService entryTypeService = Substitute.For<IEntryTypeService>();
        HomeController controller = new(entryService, entryTypeService)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

        HomeIndexViewModel model = Assert.IsType<HomeIndexViewModel>(result.Model);
        Assert.Empty(model.RecentEntries);
        await entryService.DidNotReceive().GetRecentAsync(Arg.Any<int>());
    }

    [Fact]
    public async Task Index_SignedIn_LoadsRecentEntriesAndTypes()
    {
        IEntryService entryService = Substitute.For<IEntryService>();
        IEntryTypeService entryTypeService = Substitute.For<IEntryTypeService>();
        DefaultHttpContext httpContext = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, "user-1") }, "TestAuth"))
        };
        HomeController controller = new(entryService, entryTypeService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        await controller.Index();

        await entryService.Received(1).GetRecentAsync(Arg.Any<int>());
        await entryTypeService.Received(1).GetAllWithCountAsync();
    }
}