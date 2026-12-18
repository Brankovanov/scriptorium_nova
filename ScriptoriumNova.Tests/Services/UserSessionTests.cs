using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;

namespace ScriptoriumNova.Tests.Services;

public sealed class UserSessionTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ServiceProvider provider;

    public UserSessionTests()
    {
        connection.Open();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddDataProtection();
        services.AddHttpContextAccessor();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager<SessionSignInManager>();
        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options => options.EventsType = typeof(UserSessionCookieEvents))
            .AddCookie(IdentityConstants.TwoFactorRememberMeScheme);
        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            options.ValidationInterval = TimeSpan.Zero;
            options.OnRefreshingPrincipal = UserSessionCookieEvents.PreserveSessionOnRefresh;
        });
        services.AddScoped<UserSessionStore>();
        services.AddScoped<UserSessionCookieEvents>();
        provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
    }

    [Fact]
    public async Task LogoutRevokesOnlyCurrentSessionAcrossScopesAndRefreshes()
    {
        await CreateUser();
        string first = await SignIn();
        string second = await SignIn();
        string refreshed;
        ClaimsPrincipal original;
        using (IServiceScope scope = provider.CreateScope())
        {
            DefaultHttpContext http = Context(scope, first);
            AuthenticateResult auth = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
            Assert.True(auth.Succeeded);
            original = auth.Principal!;
            Assert.NotNull(UserSessionStore.GetSessionId(original));
            SignInManager<ApplicationUser> manager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            ApplicationUser user = (await manager.UserManager.FindByIdAsync("user"))!;
            await manager.RefreshSignInAsync(user);
            refreshed = ResponseCookie(http);
        }
        Assert.Equal(UserSessionStore.GetSessionId(original), UserSessionStore.GetSessionId((await Authenticate(refreshed)).Principal));
        using (IServiceScope scope = provider.CreateScope())
        {
            DefaultHttpContext http = Context(scope, refreshed);
            await http.SignOutAsync(IdentityConstants.ApplicationScheme);
            Assert.Contains("expires=", http.Response.Headers.SetCookie.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        Assert.False((await Authenticate(first)).Succeeded);
        Assert.False((await Authenticate(refreshed)).Succeeded);
        Assert.True((await Authenticate(second)).Succeeded);
        using IServiceScope check = provider.CreateScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<UserSessionStore>().IsValidAsync(original));
    }

    [Fact]
    public async Task PasswordStampChangeRefreshesCurrentSessionAndInvalidatesOtherCookie()
    {
        await CreateUser();
        string current = await SignIn();
        string other = await SignIn();
        string refreshed;
        using (IServiceScope scope = provider.CreateScope())
        {
            DefaultHttpContext http = Context(scope, current);
            AuthenticateResult auth = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
            Assert.True(auth.Succeeded);
            SignInManager<ApplicationUser> manager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            ApplicationUser user = (await manager.UserManager.FindByIdAsync("user"))!;
            Assert.True((await manager.UserManager.UpdateSecurityStampAsync(user)).Succeeded);
            await manager.RefreshSignInAsync(user);
            refreshed = ResponseCookie(http);
            Assert.Equal(UserSessionStore.GetSessionId(auth.Principal), UserSessionStore.GetSessionId(http.User));
        }
        Assert.True((await Authenticate(refreshed)).Succeeded);
        Assert.False((await Authenticate(other)).Succeeded);
    }

    [Fact]
    public async Task RevokedSessionCannotBeRefreshedByConcurrentRequest()
    {
        await CreateUser();
        string cookie = await SignIn();
        using IServiceScope request = provider.CreateScope();
        DefaultHttpContext http = Context(request, cookie);
        AuthenticateResult auth = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        Assert.True(auth.Succeeded);
        using (IServiceScope logout = provider.CreateScope())
            await Context(logout, cookie).SignOutAsync(IdentityConstants.ApplicationScheme);
        request.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        SignInManager<ApplicationUser> manager = request.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        ApplicationUser user = (await manager.UserManager.FindByIdAsync("user"))!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.RefreshSignInAsync(user));
        Assert.Equal(0, http.Response.Headers.SetCookie.Count);
    }

    [Fact]
    public async Task NewSignInRevokesTheReplacedBrowserSessionOnly()
    {
        await CreateUser();
        string replaced = await SignIn();
        string independent = await SignIn();
        string replacement;
        using (IServiceScope scope = provider.CreateScope())
        {
            DefaultHttpContext http = Context(scope, replaced);
            SignInManager<ApplicationUser> manager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            await manager.SignInAsync((await manager.UserManager.FindByIdAsync("user"))!, true);
            replacement = ResponseCookie(http);
        }
        Assert.False((await Authenticate(replaced)).Succeeded);
        Assert.True((await Authenticate(replacement)).Succeeded);
        Assert.True((await Authenticate(independent)).Succeeded);
    }

    [Fact]
    public async Task LogoutImmediatelyAfterSignInRevokesIssuedCookie()
    {
        await CreateUser();
        string cookie;
        using (IServiceScope scope = provider.CreateScope())
        {
            DefaultHttpContext http = Context(scope);
            SignInManager<ApplicationUser> manager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            await manager.SignInAsync((await manager.UserManager.FindByIdAsync("user"))!, true);
            cookie = ResponseCookie(http);
            await manager.SignOutAsync();
        }
        Assert.False((await Authenticate(cookie)).Succeeded);
    }

    [Fact]
    public async Task LegacyCookieAndTamperedClaimsFailClosed()
    {
        await CreateUser();
        using IServiceScope scope = provider.CreateScope();
        ApplicationUser user = (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync("user"))!;
        ClaimsPrincipal principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);
        CookieAuthenticationOptions options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        AuthenticationTicket ticket = new(principal, new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, IdentityConstants.ApplicationScheme);
        string cookie = options.Cookie.Name + "=" + options.TicketDataFormat.Protect(ticket);
        Assert.False((await Authenticate(cookie)).Succeeded);
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(UserSessionStore.ClaimType, new string('A', 64)));
        Assert.False(await scope.ServiceProvider.GetRequiredService<UserSessionStore>().IsValidAsync(principal));
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(UserSessionStore.ClaimType, new string('A', 64)));
        Assert.False(await scope.ServiceProvider.GetRequiredService<UserSessionStore>().IsValidAsync(principal));
    }

    [Fact]
    public async Task LogoutDoesNotDeleteCookieWhenDatabaseUnavailable()
    {
        await CreateUser();
        string cookie = await SignIn();
        using IServiceScope scope = provider.CreateScope();
        DefaultHttpContext http = Context(scope, cookie);
        connection.Close();
        await Assert.ThrowsAnyAsync<Exception>(() => http.SignOutAsync(IdentityConstants.ApplicationScheme));
        Assert.Equal(0, http.Response.Headers.SetCookie.Count);
    }

    private async Task CreateUser()
    {
        using IServiceScope scope = provider.CreateScope();
        IdentityResult result = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .CreateAsync(new ApplicationUser { Id = "user", UserName = "user", DisplayName = "User" });
        Assert.True(result.Succeeded);
    }

    private async Task<string> SignIn()
    {
        using IServiceScope scope = provider.CreateScope();
        DefaultHttpContext http = Context(scope);
        SignInManager<ApplicationUser> manager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        await manager.SignInAsync((await manager.UserManager.FindByIdAsync("user"))!, true);
        return ResponseCookie(http);
    }

    private async Task<AuthenticateResult> Authenticate(string cookie)
    {
        using IServiceScope scope = provider.CreateScope();
        return await Context(scope, cookie).AuthenticateAsync(IdentityConstants.ApplicationScheme);
    }

    private static DefaultHttpContext Context(IServiceScope scope, string? cookie = null)
    {
        DefaultHttpContext http = new() { RequestServices = scope.ServiceProvider };
        http.Request.Scheme = "https";
        if (cookie != null) http.Request.Headers.Cookie = cookie;
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        return http;
    }

    private static string ResponseCookie(DefaultHttpContext http) => http.Response.Headers.SetCookie.ToString().Split(';')[0];

    public void Dispose()
    {
        provider.Dispose();
        connection.Dispose();
    }
}
