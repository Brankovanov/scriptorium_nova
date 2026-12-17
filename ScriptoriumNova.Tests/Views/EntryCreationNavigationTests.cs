using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewComponents;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Home;
using Scriptorium_Nova.Web.ViewModels.Shared;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class EntryCreationNavigationTests : IAsyncLifetime
{
    private readonly IWorldNavigationService worldNavigation = Substitute.For<IWorldNavigationService>();
    private readonly IActiveWorldService activeWorld = Substitute.For<IActiveWorldService>();
    private readonly TestViewRenderer renderer;
    private static readonly ClaimsPrincipal SignedIn = new(new ClaimsIdentity(
        new[] { new Claim(ClaimTypes.NameIdentifier, "user-1"), new Claim(ClaimTypes.Name, "User") },
        IdentityConstants.ApplicationScheme));

    public EntryCreationNavigationTests()
    {
        IUrlHelperFactory urlFactory = Substitute.For<IUrlHelperFactory>();
        urlFactory.GetUrlHelper(Arg.Any<ActionContext>()).Returns(call =>
        {
            IUrlHelper urlHelper = Substitute.For<IUrlHelper>();
            urlHelper.ActionContext.Returns(call.Arg<ActionContext>());
            urlHelper.Content(Arg.Any<string>()).Returns(content => content.Arg<string>().Replace("~/", "/"));
            urlHelper.RouteUrl(Arg.Any<UrlRouteContext>()).Returns("/identity");
            urlHelper.Action(Arg.Any<UrlActionContext>()).Returns(actionCall =>
            {
                UrlActionContext action = actionCall.Arg<UrlActionContext>();
                RouteValueDictionary values = new(action.Values);
                string query = values.TryGetValue("worldId", out object? worldId) && worldId != null
                    ? $"?worldId={worldId}"
                    : string.Empty;
                return $"/{action.Controller ?? "Entries"}/{action.Action}{query}";
            });
            return urlHelper;
        });

        activeWorld.GetSelectionAsync().Returns(new ActiveWorldSelectionViewModel());
        renderer = new TestViewRenderer(services =>
        {
            services.AddSingleton(worldNavigation);
            services.AddSingleton(activeWorld);
            services.AddSingleton(urlFactory);
            services.AddHttpContextAccessor();
            services.AddLogging();
            services.AddIdentityCore<ApplicationUser>().AddSignInManager();
            services.AddSingleton(Substitute.For<IUserStore<ApplicationUser>>());
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await renderer.DisposeAsync();

    private static WorldListItemViewModel World(int id, WorldRole role) => new()
    {
        Id = id,
        Name = $"World {id}",
        Role = role
    };

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(1, true, true)]
    [InlineData(2, false, true)]
    [InlineData(3, false, true)]
    public async Task Index_MixedRoles_UsesSelectedWorld(int? worldId, bool canCreate, bool hasWritableWorld)
    {
        EntryIndexViewModel model = new()
        {
            WorldId = worldId,
            Worlds = new[] { World(1, WorldRole.Author), World(2, WorldRole.Reader) }
        };

        string html = await renderer.RenderAsync("/Views/Entries/Index.cshtml", model);

        Assert.Equal(hasWritableWorld, model.HasWritableWorld);
        Assert.Equal(canCreate, model.CanCreateEntry);
        Assert.Equal(canCreate, html.Contains(">Create Entry</a>", StringComparison.Ordinal));
        Assert.DoesNotContain(">Create World</a>", html);
        if (worldId == 1)
        {
            Assert.Contains("/Entries/Create?worldId=1", html);
        }
        Assert.Contains("All worlds", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Index_NoWritableWorld_OffersWorldCreation(bool hasReaderWorld)
    {
        EntryIndexViewModel model = new()
        {
            Worlds = hasReaderWorld ? new[] { World(2, WorldRole.Reader) } : Array.Empty<WorldListItemViewModel>()
        };

        string html = await renderer.RenderAsync("/Views/Entries/Index.cshtml", model);

        Assert.False(model.CanCreateEntry);
        Assert.False(model.HasWritableWorld);
        Assert.DoesNotContain(">Create Entry</a>", html);
        Assert.Contains(">Create World</a>", html);
    }

    [Theory]
    [InlineData(WorldRole.Reader, false)]
    [InlineData(WorldRole.Author, true)]
    [InlineData(WorldRole.Owner, true)]
    public async Task Component_ComputesCapabilityFromWorldMembership(WorldRole role, bool expected)
    {
        worldNavigation.GetWorldsAsync().Returns(new[] { World(1, role) });

        ViewViewComponentResult result = Assert.IsType<ViewViewComponentResult>(
            await new EntryCreationNavigationViewComponent(worldNavigation).InvokeAsync());

        Assert.Equal(expected, result.ViewData!.Model);
    }

    [Fact]
    public async Task Component_NoMemberships_OffersWorldCreation()
    {
        worldNavigation.GetWorldsAsync().Returns(Array.Empty<WorldListItemViewModel>());

        ViewViewComponentResult result = Assert.IsType<ViewViewComponentResult>(
            await new EntryCreationNavigationViewComponent(worldNavigation).InvokeAsync());

        Assert.Equal(false, result.ViewData!.Model);
    }

    [Theory]
    [InlineData(WorldRole.Reader, false)]
    [InlineData(WorldRole.Author, true)]
    [InlineData(WorldRole.Owner, true)]
    public async Task WorldDetails_ShowsOnlyWritableWorldCreation(WorldRole role, bool canCreate)
    {
        WorldDetailsViewModel model = new() { Id = 3, Name = "World", OwnerName = "Owner", Role = role };

        string html = await renderer.RenderAsync("/Views/Worlds/Details.cshtml", model);

        Assert.Equal(canCreate, html.Contains(">Create Entry</a>", StringComparison.Ordinal));
        if (canCreate)
        {
            Assert.Contains("/Entries/Create?worldId=3", html);
        }
        Assert.Contains("This world has no entries yet.", html);
    }

    [Fact]
    public async Task DirectCreateForm_WithoutWritableWorlds_ExplainsHowToProceed()
    {
        string html = await renderer.RenderAsync("/Views/Entries/Create.cshtml", new EntryFormViewModel());

        Assert.Contains("You have no worlds you can write in.", html);
        Assert.Contains("/Worlds/Create", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HomeAndLayout_UseTheCorrectCreationLinks(bool canWrite)
    {
        worldNavigation.GetWorldsAsync().Returns(canWrite
            ? new[] { World(1, WorldRole.Author), World(2, WorldRole.Reader) }
            : new[] { World(2, WorldRole.Reader) });
        HomeIndexViewModel model = new() { CanCreateEntry = canWrite };

        string html = await renderer.RenderAsync("/Views/Home/Index.cshtml", model, user: SignedIn, isMainPage: true);

        Assert.Equal(canWrite, html.Contains(">Create Entry</a>", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains(">Create an entry</a>", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains(">creating your first entry</a>", StringComparison.Ordinal));
        Assert.Equal(!canWrite, html.Contains(">Create World</a>", StringComparison.Ordinal));
        Assert.Equal(!canWrite, html.Contains(">Create a world</a>", StringComparison.Ordinal));
        Assert.Contains(">Browse entries</a>", html);
        Assert.Contains(canWrite ? "/Entries/Create" : "/Worlds/Create", html);
        await worldNavigation.Received(1).GetWorldsAsync();
    }

    [Fact]
    public async Task ActiveWorldSelector_ShowsAllWorldsAndAccessibleChoices()
    {
        ActiveWorldSelectionViewModel model = new()
        {
            ActiveWorldId = 3,
            Worlds = new[] { World(3, WorldRole.Reader), World(4, WorldRole.Author) }
        };

        string html = await renderer.RenderAsync(
            "/Views/Shared/Components/ActiveWorldNavigation/Default.cshtml", model);

        Assert.Contains("name=\"worldId\"", html);
        Assert.Contains("All worlds", html);
        Assert.Contains("value=\"3\" selected=\"selected\"", html);
        Assert.Contains("World 4", html);
        Assert.Contains("method=\"post\"", html);
    }

    [Fact]
    public async Task ErrorLayout_DoesNotQueryMemberships()
    {
        string html = await renderer.RenderAsync("/Views/Shared/Error.cshtml", new ErrorViewModel(),
            user: SignedIn, isMainPage: true, statusCode: 500);

        Assert.Contains("An unexpected error occurred", html);
        Assert.DoesNotContain(">Create Entry</a>", html);
        Assert.DoesNotContain(">Create World</a>", html);
        await worldNavigation.DidNotReceive().GetWorldsAsync();
    }

    [Fact]
    public async Task AnonymousHomeAndLayout_DoNotLoadWorldMemberships()
    {
        string html = await renderer.RenderAsync("/Views/Home/Index.cshtml", new HomeIndexViewModel(), isMainPage: true);

        Assert.Contains(">Create an account</a>", html);
        Assert.DoesNotContain(">Create Entry</a>", html);
        Assert.DoesNotContain(">Create World</a>", html);
        await worldNavigation.DidNotReceive().GetWorldsAsync();
    }
}
