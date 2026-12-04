using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Profile;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Controllers;

public sealed class ProfileEmailControllerTests : IDisposable
{
    private readonly TestIdentityHost host = new();
    private readonly IServiceScope scope;
    private readonly IProfileEmailService email = Substitute.For<IProfileEmailService>();
    private readonly IProfileService profile = Substitute.For<IProfileService>();
    private readonly SignInManager<ApplicationUser> signIn;
    private readonly ProfileEmailController controller;

    public ProfileEmailControllerTests()
    {
        scope = host.CreateScope();
        signIn = Substitute.For<SignInManager<ApplicationUser>>(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            Substitute.For<IHttpContextAccessor>(), Substitute.For<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Options.Create(new IdentityOptions()), Substitute.For<ILogger<SignInManager<ApplicationUser>>>(),
            Substitute.For<IAuthenticationSchemeProvider>(), Substitute.For<IUserConfirmation<ApplicationUser>>());
        controller = new ProfileEmailController(email, profile, signIn)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>())
        };
        email.IsAvailable.Returns(true);
        profile.GetAsync().Returns(new ProfileViewModel());
    }

    public void Dispose() { scope.Dispose(); host.Dispose(); }

    [Fact]
    public void Routes_RequireAuthenticationAntiforgeryAndRequestLimits()
    {
        Assert.NotNull(typeof(ProfileEmailController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.True(typeof(ProfileEmailController).GetCustomAttribute<ResponseCacheAttribute>()!.NoStore);
        foreach (var method in typeof(ProfileEmailController).GetMethods().Where(method => method.GetCustomAttribute<HttpPostAttribute>() != null))
        {
            Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }
        Assert.NotNull(typeof(ProfileEmailController).GetMethod("Index", [typeof(ChangeEmailViewModel)])!
            .GetCustomAttribute<EnableRateLimitingAttribute>());
    }

    [Fact]
    public async Task DisabledFeature_AllActionsRedirectWithExplicitMessage()
    {
        email.IsAvailable.Returns(false);
        Assert.IsType<RedirectToActionResult>(await controller.Index());
        Assert.IsType<RedirectToActionResult>(await controller.Index(new ChangeEmailViewModel()));
        Assert.IsType<RedirectToActionResult>(await controller.Confirm(new ConfirmEmailChangeViewModel()));
        Assert.IsType<RedirectToActionResult>(await controller.ConfirmPost(new ConfirmEmailChangeViewModel()));
        Assert.NotNull(controller.TempData["Error"]);
        await email.DidNotReceive().RequestChangeAsync(Arg.Any<string>(), Arg.Any<string>());
        await email.DidNotReceive().ConfirmChangeAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmationGet_DoesNotChangeAccount()
    {
        Assert.IsType<ViewResult>(await controller.Confirm(new ConfirmEmailChangeViewModel { Email = "new@test.local", Code = "code" }));
        await email.DidNotReceive().ConfirmChangeAsync(Arg.Any<string>(), Arg.Any<string>());
        Assert.Equal("no-referrer", controller.Response.Headers["Referrer-Policy"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestFailure_ClearsPasswordAndRetainsAddressAndErrors(bool invalid)
    {
        var model = new ChangeEmailViewModel { NewEmail = "new@test.local", CurrentPassword = "secret" };
        controller.ModelState.SetModelValue("CurrentPassword", "secret", "secret");
        if (invalid) controller.ModelState.AddModelError("NewEmail", "Invalid email");
        email.RequestChangeAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(ServiceResult.Failure("Delivery failed"));
        Assert.IsType<ViewResult>(await controller.Index(model));
        Assert.Empty(model.CurrentPassword);
        Assert.Equal("new@test.local", model.NewEmail);
        Assert.Null(controller.ModelState["CurrentPassword"]!.AttemptedValue);
        Assert.False(controller.ModelState.IsValid);
        if (invalid) await email.DidNotReceive().RequestChangeAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmationFailure_DoesNotRefreshSession()
    {
        email.ConfirmChangeAsync("new@test.local", "code").Returns(ServiceResult.Failure("Invalid token"));
        var result = Assert.IsType<ViewResult>(await controller.ConfirmPost(new ConfirmEmailChangeViewModel { Email = "new@test.local", Code = "code" }));
        Assert.Equal("Confirm", result.ViewName);
        Assert.False(controller.ModelState.IsValid);
        await signIn.DidNotReceive().RefreshSignInAsync(Arg.Any<ApplicationUser>());
    }

    [Fact]
    public async Task SuccessfulConfirmation_RefreshesSessionAndReportsNewLogin()
    {
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id)], IdentityConstants.ApplicationScheme));
        email.ConfirmChangeAsync("new@test.local", "code").Returns(ServiceResult.Success());
        var result = Assert.IsType<RedirectToActionResult>(await controller.ConfirmPost(new ConfirmEmailChangeViewModel { Email = "new@test.local", Code = "code" }));
        Assert.Equal("Profile", result.ControllerName);
        await signIn.Received(1).RefreshSignInAsync(user);
        Assert.NotNull(controller.TempData["Success"]);
    }
}
