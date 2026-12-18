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
    public async Task SeedAsync_PreservesProfilePasswordAcrossRestarts()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(provider);
        const string profilePassword = "Profile-Passw0rd!";
        string stamp;
        await using (AsyncServiceScope change = provider.CreateAsyncScope())
        {
            var users = change.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            ApplicationUser admin = (await users.FindByEmailAsync(AdminEmail))!;
            Assert.True((await users.ChangePasswordAsync(admin, AdminPassword, profilePassword)).Succeeded);
            stamp = admin.SecurityStamp!;
        }

        await SeedAsync(provider);
        await using ServiceProvider changedConfig = BuildServices(AdminEmail, "Other-Passw0rd!");
        await SeedAsync(changedConfig);
        await using AsyncServiceScope verify = changedConfig.CreateAsyncScope();
        var verifyUsers = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser saved = (await verifyUsers.FindByEmailAsync(AdminEmail))!;
        Assert.True(await verifyUsers.CheckPasswordAsync(saved, profilePassword));
        Assert.False(await verifyUsers.CheckPasswordAsync(saved, AdminPassword));
        Assert.Equal(stamp, saved.SecurityStamp);
    }

    [Fact]
    public async Task Recovery_ResetsPasswordWithoutChangingProfileRolesOrWorlds()
    {
        await using ServiceProvider initial = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(initial);
        string stamp;
        await using (AsyncServiceScope customize = initial.CreateAsyncScope())
        {
            var users = customize.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            ApplicationUser admin = (await users.FindByEmailAsync(AdminEmail))!;
            admin.DisplayName = "Custom name";
            admin.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1);
            Assert.True((await users.UpdateAsync(admin)).Succeeded);
            stamp = admin.SecurityStamp!;
        }

        const string recoveredPassword = "Recovered-Passw0rd!";
        await using ServiceProvider recovery = BuildServices(AdminEmail, recoveredPassword);
        await using (AsyncServiceScope scope = recovery.CreateAsyncScope())
        {
            await IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider);
        }
        await SeedAsync(initial);
        await using AsyncServiceScope verify = recovery.CreateAsyncScope();
        var verifyUsers = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser saved = (await verifyUsers.FindByEmailAsync(AdminEmail))!;
        Assert.True(await verifyUsers.CheckPasswordAsync(saved, recoveredPassword));
        Assert.False(await verifyUsers.CheckPasswordAsync(saved, AdminPassword));
        Assert.NotEqual(stamp, saved.SecurityStamp);
        Assert.Equal("Custom name", saved.DisplayName);
        Assert.True(saved.EmailConfirmed);
        Assert.True(await verifyUsers.IsLockedOutAsync(saved));
        Assert.Equal(new[] { RoleNames.Administrator, RoleNames.User }, (await verifyUsers.GetRolesAsync(saved)).OrderBy(role => role));
        var context = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await context.Worlds.CountAsync());
        Assert.Equal(5, await context.EntryTypes.CountAsync());
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal("account.administrator_password_recovered", log.Action);
        Assert.Equal("system:admin-password-recovery", log.ActorId);
        Assert.Equal(saved.Id, log.SubjectUserId);
        Assert.Null(log.Detail);
        Assert.Null(log.WorldId);
    }

    [Fact]
    public async Task Recovery_AuditFailureRollsBackPasswordAndSecurityStamp()
    {
        await using ServiceProvider initial = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(initial);
        string stamp;
        await using (AsyncServiceScope setup = initial.CreateAsyncScope())
        {
            var users = setup.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            stamp = (await users.FindByEmailAsync(AdminEmail))!.SecurityStamp!;
            var context = setup.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_recovery_audit BEFORE INSERT ON ActivityLogEntries BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
        }
        await using ServiceProvider recovery = BuildServices(AdminEmail, "Recovered-Passw0rd!");
        await using (AsyncServiceScope scope = recovery.CreateAsyncScope())
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider));
        }
        await using AsyncServiceScope verify = initial.CreateAsyncScope();
        var verifyUsers = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser saved = (await verifyUsers.FindByEmailAsync(AdminEmail))!;
        Assert.True(await verifyUsers.CheckPasswordAsync(saved, AdminPassword));
        Assert.False(await verifyUsers.CheckPasswordAsync(saved, "Recovered-Passw0rd!"));
        Assert.Equal(stamp, saved.SecurityStamp);
        Assert.Empty(await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>().ActivityLogEntries.ToListAsync());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(AdminEmail, null)]
    [InlineData(null, AdminPassword)]
    [InlineData(" ", AdminPassword)]
    [InlineData(AdminEmail, " ")]
    public async Task Recovery_MissingConfigurationFailsWithoutCreatingAccounts(string? email, string? password)
    {
        await using ServiceProvider provider = BuildServices(email, password);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider));
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Roles.ToListAsync());
    }

    [Fact]
    public async Task Recovery_MissingAccountFailsWithoutSeeding()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, AdminPassword);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider));
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Roles.ToListAsync());
        Assert.Empty(await context.Worlds.ToListAsync());
    }

    [Fact]
    public async Task Recovery_NonAdministratorFailsWithoutGrantingRoles()
    {
        await using ServiceProvider provider = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(provider);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser admin = (await users.FindByEmailAsync(AdminEmail))!;
        Assert.True((await users.RemoveFromRoleAsync(admin, RoleNames.Administrator)).Succeeded);
        string stamp = admin.SecurityStamp!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider));
        Assert.False(await users.IsInRoleAsync(admin, RoleNames.Administrator));
        Assert.Equal(stamp, admin.SecurityStamp);
        Assert.True(await users.CheckPasswordAsync(admin, AdminPassword));
    }

    [Fact]
    public async Task Recovery_WeakPasswordFailsAndPreservesExistingPassword()
    {
        await using ServiceProvider initial = BuildServices(AdminEmail, AdminPassword);
        await SeedAsync(initial);
        await using ServiceProvider recovery = BuildServices(AdminEmail, "abc");
        await using (AsyncServiceScope scope = recovery.CreateAsyncScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider));
        }
        await using AsyncServiceScope verify = initial.CreateAsyncScope();
        var users = verify.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await users.CheckPasswordAsync((await users.FindByEmailAsync(AdminEmail))!, AdminPassword));
        Assert.Empty(await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>().ActivityLogEntries.ToListAsync());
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