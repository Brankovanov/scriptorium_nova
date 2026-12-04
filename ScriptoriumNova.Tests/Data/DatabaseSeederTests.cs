using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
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

    private static ServiceProvider BuildServices(ApplicationDbContext context, ILoggerFactory? loggerFactory = null)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:DemoUsers"] = "true"
            })
            .Build();

        ServiceCollection services = new();
        services.AddLogging();
        if (loggerFactory != null)
        {
            services.AddSingleton(loggerFactory);
        }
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
    public async Task SeedAsync_ResolvesDefaultsWithDifferentDatabaseIds()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, UserId);
        context.EntryTypes.RemoveRange(context.EntryTypes);
        await context.SaveChangesAsync();

        List<EntryType> types = DefaultEntryTypes.Create();
        for (int index = 0; index < types.Count; index++)
        {
            types[index].Id = 101 + index;
            types[index].WorldId = world.Id;
        }
        context.EntryTypes.AddRange(types);
        context.EntryTypes.Add(new EntryType { Id = 1, WorldId = world.Id, Name = "Guild" });
        await context.SaveChangesAsync();
        await using ServiceProvider provider = BuildServices(context);

        await DatabaseSeeder.SeedAsync(provider);
        await DatabaseSeeder.SeedAsync(provider);

        var entries = await context.Entries.ToListAsync();
        Assert.Equal(8, entries.Count);
        Assert.Equal(2, entries.Count(entry => entry.EntryTypeId == 101));
        Assert.Equal(2, entries.Count(entry => entry.EntryTypeId == 102));
        Assert.Equal(2, entries.Count(entry => entry.EntryTypeId == 103));
        Assert.Single(entries, entry => entry.EntryTypeId == 104);
        Assert.Single(entries, entry => entry.EntryTypeId == 105);
        Assert.DoesNotContain(entries, entry => entry.EntryTypeId == 1);
    }

    [Fact]
    public async Task SeedAsync_MissingDefaultLogsWarningWithoutCreatingPartialDemoData()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUserWithWorld(context, UserId);
        EntryType faction = await context.EntryTypes.SingleAsync(type => type.Name == DefaultEntryTypes.Faction);
        faction.Name = "Guild";
        await context.SaveChangesAsync();

        ILogger logger = Substitute.For<ILogger>();
        ILoggerFactory loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(nameof(DatabaseSeeder)).Returns(logger);
        await using ServiceProvider provider = BuildServices(context, loggerFactory);

        await DatabaseSeeder.SeedAsync(provider);

        Assert.Empty(await context.Entries.ToListAsync());
        Assert.Empty(await context.Notes.ToListAsync());
        Assert.True(await context.EntryTypes.AnyAsync(type => type.Name == "Guild"));
        var warning = Assert.Single(logger.ReceivedCalls(), call =>
            call.GetMethodInfo().Name == nameof(ILogger.Log) &&
            Equals(call.GetArguments()[0], LogLevel.Warning));
        Assert.Contains(DefaultEntryTypes.Faction, warning.GetArguments()[2]?.ToString());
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
