using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldAccessServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private int SeedWorld()
    {
        using ApplicationDbContext context = factory.CreateContext();

        foreach (string id in new[] { "owner", "author", "reader", "outsider" })
        {
            TestData.AddUser(context, id);
        }

        World world = TestData.AddWorld(context, "owner");
        TestData.AddMember(context, world.Id, "author", WorldRole.Author);
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);

        return world.Id;
    }

    private static WorldAccessService CreateService(ApplicationDbContext context, string userId) =>
        new(context, TestData.CurrentUser(userId));

    [Theory]
    [InlineData("owner", WorldRole.Owner)]
    [InlineData("owner", WorldRole.Reader)]
    [InlineData("author", WorldRole.Author)]
    [InlineData("author", WorldRole.Reader)]
    [InlineData("reader", WorldRole.Reader)]
    public async Task RequireRoleAsync_RoleIsEnough_ReturnsRole(string userId, WorldRole minimum)
    {
        int worldId = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();

        WorldRole role = await CreateService(context, userId).RequireRoleAsync(worldId, minimum);

        Assert.True(role >= minimum);
    }

    [Theory]
    [InlineData("author", WorldRole.Owner)]
    [InlineData("reader", WorldRole.Author)]
    [InlineData("reader", WorldRole.Owner)]
    public async Task RequireRoleAsync_RoleTooLow_ThrowsForbidden(string userId, WorldRole minimum)
    {
        int worldId = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService(context, userId).RequireRoleAsync(worldId, minimum));
    }

    [Fact]
    public async Task RequireRoleAsync_NonMember_ThrowsNotFound()
    {
        int worldId = SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context, "outsider").RequireRoleAsync(worldId, WorldRole.Reader));
    }

    [Fact]
    public async Task RequireRoleAsync_UnknownWorld_ThrowsNotFound()
    {
        SeedWorld();
        await using ApplicationDbContext context = factory.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context, "owner").RequireRoleAsync(9999, WorldRole.Reader));
    }
}