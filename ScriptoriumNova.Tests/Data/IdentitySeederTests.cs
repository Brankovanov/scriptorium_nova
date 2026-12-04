using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;

namespace ScriptoriumNova.Tests.Data;

public sealed class IdentitySeederTests : IDisposable
{
    private const string AdminEmail = "admin@scriptorium.test";
    private const string AdminPassword = "Test-Passw0rd!";

    private readonly SqliteConnection connection;

    public IdentitySeederTests()
    {
        connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
    }

    public void Dispose() => connection.Dispose();

    private ServiceProvider BuildServices(
        string? email,
        string? password,
        bool demoUsers = false,
        string environmentName = "Production")
    {
        Dictionary<string, string?> settings = new();

        if (demoUsers)
        {
            settings["Seed:DemoUsers"] = "true";
        }

        if (email != null)
        {
            settings["Seed:AdminEmail"] = email;
        }

        if (password != null)
        {
            settings["Seed:AdminPassword"] = password;
        }

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        ServiceCollection services = new();
        services.AddLogging();
        services.AddDataProtection();
        services.AddSingleton(configuration);
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(environmentName));
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        ServiceProvider provider = services.BuildServiceProvider();

        using IServiceScope scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();

        return provider;
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public TestHostEnvironment(string environmentName)
        {
            EnvironmentName = environmentName;
        }

        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "ScriptoriumNova.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static async Task SeedAsync(ServiceProvider provider)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await IdentitySeeder.SeedAsync(scope.ServiceProvider);
    }

    [Fact]
    public async Task SeedAsync_CreatesBothRoles()
    {
        await using ServiceProvider provider = BuildServices(null, null);

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        RoleManager<IdentityRole> roles = verify.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        Assert.True(await roles.RoleExistsAsync(RoleNames.User));
        Assert.True(await roles.RoleExistsAsync(RoleNames.Administrator));
    }

    [Fact]
    public async Task SeedAsync_RunTwice_DoesNotDuplicateRolesOrAdmin()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, AdminPassword);

        await SeedAsync(provider);
        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        ApplicationDbContext context = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(2, await context.Roles.CountAsync());
        Assert.Equal(1, await context.Users.CountAsync());
        Assert.Equal(1, await context.Worlds.CountAsync());
        Assert.Equal(1, await context.WorldMembers.CountAsync());
        Assert.Equal(5, await context.EntryTypes.CountAsync());
        int worldId = (await context.Worlds.SingleAsync()).Id;
        Assert.All(await context.EntryTypes.ToListAsync(), type => Assert.Equal(worldId, type.WorldId));
    }

    [Fact]
    public async Task SeedAsync_WithConfiguration_CreatesAdminInBothRoles()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, AdminPassword);

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        UserManager<ApplicationUser> users = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        ApplicationUser admin = await users.FindByEmailAsync(AdminEmail)
            ?? throw new InvalidOperationException("Admin was not created.");
        IList<string> roles = await users.GetRolesAsync(admin);

        Assert.Contains(RoleNames.Administrator, roles);
        Assert.Contains(RoleNames.User, roles);
        Assert.True(await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Worlds.AnyAsync(world => world.OwnerId == admin.Id));
        Assert.NotEqual(AdminPassword, admin.PasswordHash);
        Assert.False(string.IsNullOrWhiteSpace(admin.DisplayName));
    }

    [Fact]
    public async Task SeedAsync_UpdatesExistingAdminPasswordFromConfiguration()
    {
        await using ServiceProvider initialProvider = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(initialProvider);

        const string updatedPassword = "New-Test-Passw0rd!";
        await using ServiceProvider updatedProvider = BuildServices(AdminEmail, updatedPassword);
        await SeedAsync(updatedProvider);

        await using AsyncServiceScope verify = updatedProvider.CreateAsyncScope();
        UserManager<ApplicationUser> users = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser admin = await users.FindByEmailAsync(AdminEmail)
            ?? throw new InvalidOperationException("Admin was not created.");

        Assert.True(await users.CheckPasswordAsync(admin, updatedPassword));
        Assert.False(await users.CheckPasswordAsync(admin, AdminPassword));
    }

    [Fact]
    public async Task SeedAsync_ExistingUsersReceiveAnOwnedWorld()
    {
        await using ServiceProvider provider = BuildServices(null, null);
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            ApplicationDbContext context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.Users.Add(new ApplicationUser
            {
                Id = "existing-user",
                UserName = "existing-user@test.local",
                Email = "existing-user@test.local",
                DisplayName = "Existing User"
            });
            await context.SaveChangesAsync();
        }

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        ApplicationDbContext verifyContext = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        World world = await verifyContext.Worlds.SingleAsync();

        Assert.Equal("existing-user", world.OwnerId);
        Assert.Equal(WorldRole.Owner, (await verifyContext.WorldMembers.SingleAsync()).Role);
    }

    [Fact]
    public async Task SeedAsync_DoesNotRestoreRenamedOrDeletedWorldTypes()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(provider);
        await using (AsyncServiceScope customize = provider.CreateAsyncScope())
        {
            var context = customize.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            EntryType faction = await context.EntryTypes.SingleAsync(type => type.Name == "Faction");
            faction.Name = "Guild";
            context.EntryTypes.Remove(await context.EntryTypes.SingleAsync(type => type.Name == "Event"));
            await context.SaveChangesAsync();
        }

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        var verifyContext = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(4, await verifyContext.EntryTypes.CountAsync());
        Assert.True(await verifyContext.EntryTypes.AnyAsync(type => type.Name == "Guild"));
        Assert.False(await verifyContext.EntryTypes.AnyAsync(type => type.Name == "Faction" || type.Name == "Event"));
    }

    [Fact]
    public async Task SeedAsync_WithoutAdminConfiguration_CreatesNoUsersAndDoesNotThrow()
    {
        await using ServiceProvider provider = BuildServices(null, null);

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        ApplicationDbContext context = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await context.Users.CountAsync());
    }

    [Fact]
    public async Task SeedAsync_WithWeakAdminPassword_Throws()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, "abc");

        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(provider));
    }

    [Fact]
    public async Task SeedAsync_DemoUsersEnabled_CreatesDemoOwner()
    {
        await using ServiceProvider provider = BuildServices(
            null, null, demoUsers: true, environmentName: Environments.Development);

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        UserManager<ApplicationUser> users = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.NotNull(await users.FindByEmailAsync(IdentitySeeder.DemoOwnerEmail));
    }

    [Fact]
    public async Task SeedAsync_DemoUsersEnabledOutsideDevelopment_CreatesNoDemoOwner()
    {
        await using ServiceProvider provider = BuildServices(
            null, null, demoUsers: true, environmentName: Environments.Production);

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        UserManager<ApplicationUser> users = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Null(await users.FindByEmailAsync(IdentitySeeder.DemoOwnerEmail));
    }

    [Fact]
    public async Task SeedAsync_DemoUsersDisabled_CreatesNoDemoOwner()
    {
        await using ServiceProvider provider = BuildServices(null, null);

        await SeedAsync(provider);

        await using AsyncServiceScope verify = provider.CreateAsyncScope();
        UserManager<ApplicationUser> users = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Null(await users.FindByEmailAsync(IdentitySeeder.DemoOwnerEmail));
    }
}