using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scriptorium_Nova.Web.Data.Models;
using ScriptoriumNova.Tests.Infrastructure;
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

public class ProfileControllerTests : IDisposable
{
    private readonly TestIdentityHost host = new();
    private readonly IServiceScope scope;
    private readonly IProfileService service = Substitute.For<IProfileService>();
    private readonly SignInManager<ApplicationUser> signIn;
    private readonly ProfileController controller;

    public ProfileControllerTests()
    {
        scope = host.CreateScope();
        signIn = Substitute.For<SignInManager<ApplicationUser>>(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            Substitute.For<IHttpContextAccessor>(), Substitute.For<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Options.Create(new IdentityOptions()), Substitute.For<ILogger<SignInManager<ApplicationUser>>>(),
            Substitute.For<IAuthenticationSchemeProvider>(), Substitute.For<IUserConfirmation<ApplicationUser>>());
        controller = new ProfileController(service, signIn, Substitute.For<IProfileEmailService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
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

    public void Dispose()
    {
        scope.Dispose();
        host.Dispose();
    }

    [Fact]
    public async Task PasswordGet_ReturnsEmptyForm()
    {
        var result = Assert.IsType<ViewResult>(await controller.ChangePassword());
        Assert.Empty(Assert.IsType<ChangePasswordViewModel>(result.Model).CurrentPassword);
        Assert.NotNull(typeof(ProfileController).GetMethod("ChangePassword", [typeof(ChangePasswordViewModel)])!
            .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PasswordFailure_ClearsSecretsPreservesErrorsAndDoesNotRefresh(bool invalidForm)
    {
        var model = new ChangePasswordViewModel { CurrentPassword = "Old-secret", NewPassword = "New-secret", ConfirmPassword = "New-secret" };
        controller.ModelState.SetModelValue("NewPassword", model.NewPassword, model.NewPassword);
        if (invalidForm)
        {
            controller.ModelState.AddModelError("NewPassword", "Invalid password");
        }
        service.ChangePasswordAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(ServiceResult.Failure("Incorrect password"));
        var result = Assert.IsType<ViewResult>(await controller.ChangePassword(model));
        Assert.Same(model, result.Model);
        Assert.Empty(model.CurrentPassword);
        Assert.Empty(model.NewPassword);
        Assert.Empty(model.ConfirmPassword);
        Assert.Null(controller.ModelState["NewPassword"]!.AttemptedValue);
        Assert.False(controller.ModelState.IsValid);
        await signIn.DidNotReceive().RefreshSignInAsync(Arg.Any<ApplicationUser>());
        if (invalidForm)
        {
            await service.DidNotReceive().ChangePasswordAsync(Arg.Any<string>(), Arg.Any<string>());
        }
    }

    [Fact]
    public async Task PasswordSuccess_RefreshesCurrentUserAndRedirectsToProfile()
    {
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id)], IdentityConstants.ApplicationScheme));
        service.ChangePasswordAsync("Old", "New").Returns(ServiceResult.Success());
        var result = Assert.IsType<RedirectToActionResult>(await controller.ChangePassword(
            new ChangePasswordViewModel { CurrentPassword = "Old", NewPassword = "New", ConfirmPassword = "New" }));
        await signIn.Received(1).RefreshSignInAsync(user);
        Assert.Equal("Index", result.ActionName);
        Assert.NotNull(controller.TempData["Success"]);
    }

    [Theory]
    [InlineData("", "New-Passw0rd!", "New-Passw0rd!", false)]
    [InlineData("Old", "New-Passw0rd!", "Mismatch", false)]
    [InlineData("Old", "short", "short", false)]
    [InlineData("Old", "New-Passw0rd!", "New-Passw0rd!", true)]
    public void PasswordModel_RequiresCurrentPasswordAndMatchingConfirmation(string current, string next, string confirm, bool valid)
    {
        var model = new ChangePasswordViewModel { CurrentPassword = current, NewPassword = next, ConfirmPassword = confirm };
        Assert.Equal(valid, System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model,
            new System.ComponentModel.DataAnnotations.ValidationContext(model), new List<System.ComponentModel.DataAnnotations.ValidationResult>(), true));
    }
}
