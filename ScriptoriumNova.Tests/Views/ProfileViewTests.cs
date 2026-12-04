using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.ViewModels.Profile;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class ProfileViewTests : IAsyncLifetime
{
    private readonly IUserStore<ApplicationUser> userStore = Substitute.For<IUserStore<ApplicationUser>>();
    private readonly TestViewRenderer renderer;

    public ProfileViewTests()
    {
        userStore.FindByIdAsync("me", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ApplicationUser?>(new ApplicationUser
            {
                UserName = "person@example.com",
                Email = "person@example.com",
                DisplayName = "Display Name"
            }));
        renderer = new TestViewRenderer(services =>
        {
            services.AddHttpContextAccessor();
            services.AddIdentityCore<ApplicationUser>().AddSignInManager();
            services.AddSingleton(userStore);
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await renderer.DisposeAsync();

    [Fact]
    public async Task Profile_EncodesAccountDetailsAndShowsErrorsWithReadOnlyEmailAndRoles()
    {
        var model = new ProfileViewModel
        {
            DisplayName = "<script>name</script>", Email = "<script>email</script>", Roles = ["<b>role</b>"]
        };
        var errors = new ModelStateDictionary();
        errors.AddModelError("DisplayName", "Name update failed");
        string html = await renderer.RenderAsync("/Views/Profile/Index.cshtml", model, errors,
            controllerName: "Profile", actionName: "Index");
        Assert.Contains("action=\"/Profile\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("Name update failed", html);
        Assert.Contains("name=\"DisplayName\"", html);
        Assert.Contains("&lt;script&gt;name&lt;/script&gt;", html);
        Assert.Contains("&lt;script&gt;email&lt;/script&gt;", html);
        Assert.Contains("&lt;b&gt;role&lt;/b&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("name=\"Email\"", html);
        Assert.DoesNotContain("name=\"Roles\"", html);
        Assert.Contains("href=\"/Profile/Password\"", html);
    }

    [Fact]
    public async Task PasswordForm_UsesProtectedRouteAndPasswordInputsWithoutEchoingSecrets()
    {
        var errors = new ModelStateDictionary();
        errors.AddModelError(string.Empty, "Incorrect current password");
        string html = await renderer.RenderAsync("/Views/Profile/ChangePassword.cshtml", new ChangePasswordViewModel(), errors,
            controllerName: "Profile", actionName: "ChangePassword");
        Assert.Contains("action=\"/Profile/Password\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("Incorrect current password", html);
        Assert.Contains("autocomplete=\"current-password\"", html);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(html, "type=\"password\"").Count);
        Assert.Contains("href=\"/Profile\"", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Navbar_ShowsProfileDisplayNameInsteadOfEmailForSignedInUsers(bool signedIn)
    {
        ClaimsPrincipal user = signedIn
            ? new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "me")], IdentityConstants.ApplicationScheme))
            : new ClaimsPrincipal(new ClaimsIdentity());
        string html = await renderer.RenderAsync("/Views/Shared/_LoginPartial.cshtml", new object(), user: user);
        Assert.Equal(signedIn, html.Contains("href=\"/Profile\"", StringComparison.Ordinal));
        if (signedIn)
        {
            Assert.Contains("Display Name", html);
            Assert.DoesNotContain("person@example.com", html);
        }
    }
}
