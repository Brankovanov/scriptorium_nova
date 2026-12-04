using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;

namespace ScriptoriumNova.Tests.Controllers;

public class ProfileControllerTests
{
    private readonly IProfileService service = Substitute.For<IProfileService>();
    private readonly ProfileController controller;

    public ProfileControllerTests()
    {
        controller = new ProfileController(service)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>())
        };
        service.GetAsync().Returns(new ProfileViewModel { DisplayName = "Original", Email = "me@test.local", Roles = [RoleNames.User] });
    }

    [Fact]
    public void Profile_RequiresAuthenticationAndAntiforgeryAndPreventsAccountBinding()
    {
        Assert.NotNull(typeof(ProfileController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(ProfileController).GetMethod("Index", [typeof(ProfileViewModel)])!.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        foreach (string property in new[] { "Email", "EmailConfirmed", "Roles" })
        {
            Assert.NotNull(typeof(ProfileViewModel).GetProperty(property)!.GetCustomAttribute<BindNeverAttribute>());
        }
        Assert.Null(typeof(ProfileViewModel).GetProperty("Id"));
    }

    [Fact]
    public async Task Get_ReturnsCurrentProfile()
    {
        var result = Assert.IsType<ViewResult>(await controller.Index());
        Assert.Equal("me@test.local", Assert.IsType<ProfileViewModel>(result.Model).Email);
    }

    [Fact]
    public async Task InvalidForm_RetainsInputAndReloadsTrustedAccountDetails()
    {
        controller.ModelState.AddModelError("DisplayName", "Invalid name");
        var model = new ProfileViewModel { DisplayName = "Submitted", Email = "forged@test.local", EmailConfirmed = true, Roles = [RoleNames.Administrator] };
        var result = Assert.IsType<ViewResult>(await controller.Index(model));
        Assert.Same(model, result.Model);
        Assert.Equal("Submitted", model.DisplayName);
        Assert.Equal("me@test.local", model.Email);
        Assert.False(model.EmailConfirmed);
        Assert.Equal(new[] { RoleNames.User }, model.Roles);
        await service.DidNotReceive().UpdateDisplayNameAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task IdentityFailure_IsDisplayedWithoutRedirect()
    {
        service.UpdateDisplayNameAsync("Name").Returns(ServiceResult.Failure("Update failed"));
        Assert.IsType<ViewResult>(await controller.Index(new ProfileViewModel { DisplayName = "Name" }));
        Assert.Equal("Update failed", controller.ModelState["DisplayName"]!.Errors.Single().ErrorMessage);
    }

    [Fact]
    public async Task Success_RedirectsAndReportsUpdate()
    {
        service.UpdateDisplayNameAsync("Name").Returns(ServiceResult.Success());
        var result = Assert.IsType<RedirectToActionResult>(await controller.Index(new ProfileViewModel { DisplayName = "Name" }));
        Assert.Equal("Index", result.ActionName);
        Assert.NotNull(controller.TempData["Success"]);
    }

    [Fact]
    public async Task InvalidForm_StillRequiresExistingAccount()
    {
        service.GetAsync().Returns<Task<ProfileViewModel>>(_ => throw new NotFoundException("Missing account"));
        controller.ModelState.AddModelError("DisplayName", "Invalid name");
        await Assert.ThrowsAsync<NotFoundException>(() => controller.Index(new ProfileViewModel()));
    }
}
