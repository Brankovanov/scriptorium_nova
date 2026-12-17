using Microsoft.AspNetCore.Http;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace ScriptoriumNova.Tests.Services;

public class ActiveWorldServiceTests
{
    private static (ActiveWorldService Service, DefaultHttpContext Context, IWorldNavigationService Navigation) CreateService(
        IReadOnlyList<WorldListItemViewModel> worlds)
    {
        IWorldNavigationService navigation = Substitute.For<IWorldNavigationService>();
        navigation.GetWorldsAsync().Returns(worlds);
        DefaultHttpContext context = new();
        context.Request.Scheme = "https";
        ActiveWorldService service = new(new HttpContextAccessor { HttpContext = context }, navigation);
        return (service, context, navigation);
    }

    [Fact]
    public async Task GetSelectionAsync_ReturnsSelectedWorldOnlyFromMemberships()
    {
        var (service, context, _) = CreateService(new[]
        {
            new WorldListItemViewModel { Id = 5, Name = "My world", Role = WorldRole.Reader }
        });
        context.Request.Headers.Cookie = "scriptorium-active-world=5";

        ActiveWorldSelectionViewModel selection = await service.GetSelectionAsync();

        Assert.Equal(5, selection.ActiveWorldId);
        Assert.Equal("My world", Assert.Single(selection.Worlds).Name);
    }

    [Fact]
    public async Task GetSelectionAsync_ClearsWorldCookieWhenMembershipIsRevoked()
    {
        var (service, context, _) = CreateService(Array.Empty<WorldListItemViewModel>());
        context.Request.Headers.Cookie = "scriptorium-active-world=5";

        ActiveWorldSelectionViewModel selection = await service.GetSelectionAsync();

        Assert.Null(selection.ActiveWorldId);
        Assert.Contains("scriptorium-active-world", context.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public async Task SetActiveWorldAsync_PersistsMemberWorldInSecureHttpOnlyCookie()
    {
        var (service, context, _) = CreateService(new[]
        {
            new WorldListItemViewModel { Id = 5, Name = "My world", Role = WorldRole.Author }
        });

        await service.SetActiveWorldAsync(5);

        string cookie = context.Response.Headers.SetCookie.ToString();
        Assert.Contains("scriptorium-active-world=5", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SetActiveWorldAsync_NonMemberWorld_ThrowsNotFoundAndDoesNotPersist()
    {
        var (service, context, _) = CreateService(Array.Empty<WorldListItemViewModel>());

        await Assert.ThrowsAsync<NotFoundException>(() => service.SetActiveWorldAsync(99));

        Assert.Equal(0, context.Response.Headers.SetCookie.Count);
    }

    [Fact]
    public async Task SetActiveWorldAsync_AllWorlds_RemovesTheCookie()
    {
        var (service, context, _) = CreateService(Array.Empty<WorldListItemViewModel>());
        context.Request.Headers.Cookie = "scriptorium-active-world=5";

        await service.SetActiveWorldAsync(null);

        Assert.Contains("scriptorium-active-world", context.Response.Headers.SetCookie.ToString());
        Assert.Contains("expires=", context.Response.Headers.SetCookie.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
