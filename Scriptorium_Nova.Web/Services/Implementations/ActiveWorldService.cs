using System.Globalization;
using Microsoft.AspNetCore.Http;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ActiveWorldService : IActiveWorldService
{
    private const string CookieName = "scriptorium-active-world";
    private static readonly TimeSpan CookieLifetime = TimeSpan.FromDays(365);

    private readonly IHttpContextAccessor httpContextAccessor;
    private readonly IWorldNavigationService worldNavigation;

    public ActiveWorldService(IHttpContextAccessor httpContextAccessor, IWorldNavigationService worldNavigation)
    {
        this.httpContextAccessor = httpContextAccessor;
        this.worldNavigation = worldNavigation;
    }

    public async Task<ActiveWorldSelectionViewModel> GetSelectionAsync()
    {
        IReadOnlyList<WorldListItemViewModel> worlds = await worldNavigation.GetWorldsAsync();
        HttpContext httpContext = GetHttpContext();

        if (!httpContext.Request.Cookies.TryGetValue(CookieName, out string? value))
        {
            return new ActiveWorldSelectionViewModel { Worlds = worlds };
        }

        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int worldId) ||
            !worlds.Any(world => world.Id == worldId))
        {
            httpContext.Response.Cookies.Delete(CookieName);
            return new ActiveWorldSelectionViewModel { Worlds = worlds };
        }

        return new ActiveWorldSelectionViewModel { Worlds = worlds, ActiveWorldId = worldId };
    }

    public async Task<int?> GetActiveWorldIdAsync() => (await GetSelectionAsync()).ActiveWorldId;

    public async Task SetActiveWorldAsync(int? worldId)
    {
        HttpContext httpContext = GetHttpContext();
        if (!worldId.HasValue)
        {
            httpContext.Response.Cookies.Delete(CookieName);
            return;
        }

        IReadOnlyList<WorldListItemViewModel> worlds = await worldNavigation.GetWorldsAsync();
        if (!worlds.Any(world => world.Id == worldId.Value))
        {
            throw new NotFoundException($"World {worldId.Value} was not found.");
        }

        httpContext.Response.Cookies.Append(CookieName, worldId.Value.ToString(CultureInfo.InvariantCulture), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            MaxAge = CookieLifetime,
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = httpContext.Request.IsHttps
        });
    }

    private HttpContext GetHttpContext() => httpContextAccessor.HttpContext
        ?? throw new InvalidOperationException("Active-world selection requires an active HTTP request.");
}
