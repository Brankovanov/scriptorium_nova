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
    private readonly TestViewRenderer renderer = new(services =>
    {
        services.AddHttpContextAccessor();
        services.AddIdentityCore<ApplicationUser>().AddSignInManager();
        services.AddSingleton(Substitute.For<IUserStore<ApplicationUser>>());
    });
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
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Navbar_OnlySignedInUsersSeeProfileLink(bool signedIn)
    {
        ClaimsPrincipal user = signedIn
            ? new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "me")], IdentityConstants.ApplicationScheme))
            : new ClaimsPrincipal(new ClaimsIdentity());
        string html = await renderer.RenderAsync("/Views/Shared/_LoginPartial.cshtml", new object(), user: user);
        Assert.Equal(signedIn, html.Contains("My profile", StringComparison.Ordinal));
        if (signedIn)
        {
            Assert.Contains("href=\"/Profile\"", html);
        }
    }
}
