using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace ScriptoriumNova.Tests.Controllers;

public class WorldContextControllerTests
{
    [Fact]
    public void Route_RequiresAuthenticationAndAntiforgeryForWorldChanges()
    {
        Type controllerType = typeof(WorldContextController);
        Assert.NotNull(controllerType.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal("world-context", controllerType.GetCustomAttribute<RouteAttribute>()!.Template);
        MethodInfo action = controllerType.GetMethod(nameof(WorldContextController.SetActiveWorld))!;
        Assert.NotNull(action.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(action.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(action.GetParameters().Single().GetCustomAttribute<FromFormAttribute>());
    }

    [Theory]
    [InlineData(5, "worldId", 5)]
    [InlineData(null, "allWorlds", true)]
    public async Task SetActiveWorld_PersistsSelectionAndRedirectsToEntryList(int? worldId, string routeKey, object routeValue)
    {
        IActiveWorldService service = Substitute.For<IActiveWorldService>();
        WorldContextController controller = new(service);

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.SetActiveWorld(worldId));

        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Entries", result.ControllerName);
        Assert.Equal(routeValue, result.RouteValues![routeKey]);
        await service.Received(1).SetActiveWorldAsync(worldId);
    }
}
