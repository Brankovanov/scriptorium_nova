using Microsoft.AspNetCore.Mvc.ModelBinding;
using Scriptorium_Nova.Web.ViewModels.Profile;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class ProfileEmailViewTests : IAsyncLifetime
{
    private readonly TestViewRenderer renderer = new();
    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await renderer.DisposeAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Profile_OnlyOffersEmailChangeWhenDeliveryAvailable(bool available)
    {
        string html = await renderer.RenderAsync("/Views/Profile/Index.cshtml", new ProfileViewModel { CanChangeEmail = available },
            controllerName: "Profile", actionName: "Index");
        Assert.Equal(available, html.Contains("href=\"/Profile/Email\"", StringComparison.Ordinal));
        Assert.Equal(!available, html.Contains("Email changes are unavailable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Request_RendersProtectedFormWithValidation()
    {
        var errors = new ModelStateDictionary();
        errors.AddModelError(string.Empty, "Delivery failed");
        string html = await renderer.RenderAsync("/Views/ProfileEmail/Index.cshtml", new ChangeEmailViewModel { NewEmail = "new@test.local" }, errors,
            controllerName: "ProfileEmail", actionName: "Index");
        Assert.Contains("action=\"/Profile/Email\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("autocomplete=\"current-password\"", html);
        Assert.Contains("value=\"new@test.local\"", html);
        Assert.Contains("Delivery failed", html);
    }

    [Fact]
    public async Task Confirmation_EncodesValuesAndPostsToProtectedConfirmationRoute()
    {
        string html = await renderer.RenderAsync("/Views/ProfileEmail/Confirm.cshtml",
            new ConfirmEmailChangeViewModel { Email = "<script>email</script>", Code = "<script>token</script>" },
            controllerName: "ProfileEmail", actionName: "Confirm");
        Assert.Contains("action=\"/Profile/Email/Confirm\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("&lt;script&gt;email&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("name=\"Code\"", html);
        Assert.Contains("href=\"/Profile\"", html);
    }
}
