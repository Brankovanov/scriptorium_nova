using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Data;

public sealed class RelationshipTypeSeederTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task SeedAsync_AddsDefaultTypesToExistingWorldsOnce()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World first = TestData.AddUserWithWorld(context, "first-owner", "First world");
        World second = TestData.AddUserWithWorld(context, "second-owner", "Second world");
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton(context)
            .BuildServiceProvider();

        await RelationshipTypeSeeder.SeedAsync(provider);
        await RelationshipTypeSeeder.SeedAsync(provider);

        foreach (int worldId in new[] { first.Id, second.Id })
        {
            Assert.Equal(new[] { "based in", "member of" }, await context.RelationshipTypes
                .Where(type => type.WorldId == worldId)
                .OrderBy(type => type.Name)
                .Select(type => type.Name)
                .ToArrayAsync());
        }
        Assert.Equal(2, await context.RelationshipTypes.CountAsync(type => type.WorldId == first.Id));
        Assert.Equal(2, await context.RelationshipTypes.CountAsync(type => type.WorldId == second.Id));

        RelationshipType basedIn = await context.RelationshipTypes.SingleAsync(type =>
            type.WorldId == first.Id && type.Name == "based in");
        context.RelationshipTypes.Remove(basedIn);
        context.RelationshipTypes.Add(new RelationshipType { WorldId = first.Id, Name = "custom relation" });
        await context.SaveChangesAsync();
        await using ApplicationDbContext restartedContext = factory.CreateContext();
        ServiceProvider restartedProvider = new ServiceCollection()
            .AddSingleton(restartedContext)
            .BuildServiceProvider();
        await RelationshipTypeSeeder.SeedAsync(restartedProvider);
        Assert.False(await restartedContext.RelationshipTypes.AnyAsync(type =>
            type.WorldId == first.Id && type.Name == "based in"));
        Assert.True(await restartedContext.RelationshipTypes.AnyAsync(type =>
            type.WorldId == first.Id && type.Name == "custom relation"));
        await restartedProvider.DisposeAsync();
        await provider.DisposeAsync();
    }
}
