using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.WorldMembers;

namespace ScriptoriumNova.Tests.Controllers;

public sealed class WorldMembershipControllerTests
{
    [Theory]
    [InlineData(typeof(WorldMembersController))]
    [InlineData(typeof(WorldInvitationsController))]
    public void Controllers_RequireAuthenticationAndAntiforgery(Type type)
    {
        Assert.NotNull(type.GetCustomAttribute<AuthorizeAttribute>());
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (method.GetCustomAttribute<HttpPostAttribute>() != null)
                Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            foreach (var parameter in method.GetParameters().Where(p => p.Name is "worldId" or "id"))
                Assert.NotNull(parameter.GetCustomAttribute<FromRouteAttribute>());
        }
    }

    [Fact]
    public async Task Invite_ReportsFailureAndKeepsTrustedWorldContext()
    {
        var service = Substitute.For<IWorldMembershipService>();
        service.GetMembersAsync(7).Returns(new WorldMembersViewModel { WorldId = 7, WorldName = "Trusted" });
        service.InviteAsync(7, "test@example.com", WorldRole.Reader).Returns(ServiceResult.Failure("Already invited"));
        var controller = new WorldMembersController(service);
        var form = new InviteWorldMemberViewModel { Email = "test@example.com", Role = WorldRole.Reader };
        var view = Assert.IsType<ViewResult>(await controller.Invite(7, form));
        var model = Assert.IsType<WorldMembersViewModel>(view.Model);
        Assert.Equal(7, model.WorldId);
        Assert.Same(form, model.Invitation);
        Assert.Contains(controller.ModelState.Values.SelectMany(value => value.Errors), error => error.ErrorMessage == "Already invited");
    }

    [Fact]
    public async Task RecipientResponse_UsesCurrentUserServiceAndReportsFailure()
    {
        var service = Substitute.For<IWorldMembershipService>();
        service.RespondAsync(12, true).Returns(ServiceResult.Failure("Not found"));
        var controller = new WorldInvitationsController(service)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>())
        };
        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Accept(12));
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Not found", controller.TempData["Error"]);
    }
}
