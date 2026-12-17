using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Tags;

namespace ScriptoriumNova.Tests.Controllers;

public class WorldTagsControllerTests
{
    [Fact]
    public void Route_RequiresAuthenticationAndBindsWorldIdFromRoute()
    {
        Assert.NotNull(typeof(WorldTagsController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal("Worlds/{worldId:int}/Tags", typeof(WorldTagsController).GetCustomAttribute<RouteAttribute>()!.Template);
        ParameterInfo parameter = typeof(WorldTagsController).GetMethod(nameof(WorldTagsController.Index))!
            .GetParameters().Single();
        Assert.Equal("worldId", parameter.Name);
        Assert.NotNull(parameter.GetCustomAttribute<FromRouteAttribute>());
    }

    [Fact]
    public async Task Index_ReturnsTheWorldTagDirectory()
    {
        IWorldTagService service = Substitute.For<IWorldTagService>();
        WorldTagIndexViewModel model = new() { WorldId = 4, WorldName = "World" };
        service.GetAllAsync(4).Returns(model);
        WorldTagsController controller = new(service);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index(4));

        Assert.Same(model, result.Model);
        await service.Received(1).GetAllAsync(4);
    }
}
