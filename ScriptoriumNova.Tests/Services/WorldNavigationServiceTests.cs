using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace ScriptoriumNova.Tests.Services;

public class WorldNavigationServiceTests
{
    [Fact]
    public async Task GetWorldsAsync_ReusesMembershipLookupWithinScope()
    {
        IWorldService worlds = Substitute.For<IWorldService>();
        worlds.GetMineAsync().Returns(new[]
        {
            new WorldListItemViewModel { Id = 1, Name = "A world", Role = WorldRole.Author }
        });
        WorldNavigationService service = new(worlds);

        var first = await service.GetWorldsAsync();
        var second = await service.GetWorldsAsync();

        Assert.Same(first, second);
        Assert.Equal(1, Assert.Single(first).Id);
        await worlds.Received(1).GetMineAsync();
    }

    [Fact]
    public async Task GetWorldsAsync_NewScopeRefreshesMemberships()
    {
        IWorldService worlds = Substitute.For<IWorldService>();
        worlds.GetMineAsync().Returns(new[]
        {
            new WorldListItemViewModel { Id = 1, Name = "A world", Role = WorldRole.Reader }
        }, new[]
        {
            new WorldListItemViewModel { Id = 1, Name = "A world", Role = WorldRole.Author }
        });

        var first = await new WorldNavigationService(worlds).GetWorldsAsync();
        var second = await new WorldNavigationService(worlds).GetWorldsAsync();

        Assert.Equal(WorldRole.Reader, Assert.Single(first).Role);
        Assert.Equal(WorldRole.Author, Assert.Single(second).Role);
        await worlds.Received(2).GetMineAsync();
    }

    [Fact]
    public async Task GetWorldsAsync_PropagatesFailures()
    {
        IWorldService worlds = Substitute.For<IWorldService>();
        worlds.GetMineAsync().Returns(Task.FromException<IEnumerable<WorldListItemViewModel>>(new InvalidOperationException("Database unavailable")));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new WorldNavigationService(worlds).GetWorldsAsync());

        Assert.Equal("Database unavailable", error.Message);
    }
}
