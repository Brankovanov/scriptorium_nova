using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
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

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "ScriptoriumNova.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static ServiceProvider BuildServices(ApplicationDbContext context)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:DemoUsers"] = "true"
            })
            .Build();

        ServiceCollection services = new();
        services.AddSingleton(context);
        services.AddSingleton(configuration);
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment());
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task SeedAsync_AssociatesSampleEntriesAndNotesWithWorldOwner_AndIsIdempotent()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        var world = TestData.AddUserWithWorld(context, UserId);
        await using ServiceProvider provider = BuildServices(context);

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
        await using ServiceProvider provider = BuildServices(context);

        await DatabaseSeeder.SeedAsync(provider);

        Assert.True(await context.Entries.AnyAsync());
        Assert.True(await context.Entries.AllAsync(entry => entry.WorldId == demoWorldId));
    }
}
