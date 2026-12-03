using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Data;

public sealed class DatabaseSeederTests : IDisposable
{
    private const string UserId = "database-seeder-user";
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task SeedAsync_AssociatesSampleEntriesAndNotesWithWorldOwner_AndIsIdempotent()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, UserId);
        ServiceCollection services = new();
        services.AddSingleton(context);
        await using ServiceProvider provider = services.BuildServiceProvider();

        await DatabaseSeeder.SeedAsync(provider);
        await DatabaseSeeder.SeedAsync(provider);

        var entries = await context.Entries.Include(entry => entry.Notes).ToListAsync();
        Assert.Equal(8, entries.Count);
        Assert.All(entries, entry =>
        {
            Assert.Equal(world.Id, entry.WorldId);
            Assert.Equal(UserId, entry.CreatedById);
            Assert.All(entry.Notes, note => Assert.Equal(UserId, note.AuthorId));
        });
    }

    [Fact]
    public async Task SeedAsync_PrefersTheDemoOwnersWorld()
    {
        using TestDbFactory factory = new();
        int demoWorldId;

        await using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUserWithWorld(setup, "someone-else", "First world");

            ApplicationUser demoOwner = new()
            {
                Id = "demo-owner",
                UserName = IdentitySeeder.DemoOwnerEmail,
                Email = IdentitySeeder.DemoOwnerEmail,
                DisplayName = "Demo Owner"
            };
            setup.Users.Add(demoOwner);
            setup.SaveChanges();

            demoWorldId = TestData.AddWorld(setup, demoOwner.Id, "Demo world").Id;
        }

        await using ApplicationDbContext context = factory.CreateContext();
        ServiceCollection services = new();
        services.AddSingleton(context);
        await using ServiceProvider provider = services.BuildServiceProvider();

        await DatabaseSeeder.SeedAsync(provider);

        Assert.True(await context.Entries.AnyAsync());
        Assert.True(await context.Entries.AllAsync(entry => entry.WorldId == demoWorldId));
    }
}
