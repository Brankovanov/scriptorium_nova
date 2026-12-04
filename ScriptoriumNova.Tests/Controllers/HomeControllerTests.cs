using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using System.Security.Claims;
using Scriptorium_Nova.Web.ViewModels.Home;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using Scriptorium_Nova.Web.Common;

namespace ScriptoriumNova.Tests.Controllers;

public class HomeControllerTests
{
    private static HomeController CreateController() => new(
        Substitute.For<IEntryService>(),
        Substitute.For<IEntryTypeService>(),
        Substitute.For<IWorldNavigationService>())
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
        IWorldNavigationService worldNavigation = Substitute.For<IWorldNavigationService>();
        HomeController controller = new(entryService, entryTypeService, worldNavigation)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

        HomeIndexViewModel model = Assert.IsType<HomeIndexViewModel>(result.Model);
        Assert.Empty(model.RecentEntries);
        Assert.False(model.CanCreateEntry);
        await entryService.DidNotReceive().GetRecentAsync(Arg.Any<int>());
        await worldNavigation.DidNotReceive().GetWorldsAsync();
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
        HomeController controller = new(entryService, entryTypeService, Substitute.For<IWorldNavigationService>())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        await controller.Index();

        await entryService.Received(1).GetRecentAsync(Arg.Any<int>());
        await entryTypeService.Received(1).GetAllWithCountAsync();
    }

    [Theory]
    [InlineData(WorldRole.Reader, false)]
    [InlineData(WorldRole.Author, true)]
    [InlineData(WorldRole.Owner, true)]
    public async Task Index_SignedIn_ExposesWritableWorldCapability(WorldRole role, bool expected)
    {
        IWorldNavigationService worldNavigation = Substitute.For<IWorldNavigationService>();
        worldNavigation.GetWorldsAsync().Returns(new[]
        {
            new WorldListItemViewModel { Id = 1, Name = "World", Role = role }
        });
        DefaultHttpContext httpContext = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, "user-1") }, "TestAuth"))
        };
        HomeController controller = new(Substitute.For<IEntryService>(), Substitute.For<IEntryTypeService>(), worldNavigation)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index());

        Assert.Equal(expected, Assert.IsType<HomeIndexViewModel>(result.Model).CanCreateEntry);
        await worldNavigation.Received(1).GetWorldsAsync();
    }
}