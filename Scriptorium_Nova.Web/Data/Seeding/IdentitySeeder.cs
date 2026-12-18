using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Seeding;

public static class IdentitySeeder
{
    // Public demo credentials, seeded only when 'Seed:DemoUsers' is true (Development).
    public const string DemoOwnerEmail = "owner@scriptorium.demo";
    public const string DemoPassword = "Demo-Passw0rd!";

    private const string AdminEmailKey = "Seed:AdminEmail";
    private const string AdminPasswordKey = "Seed:AdminPassword";
    private const string DemoUsersKey = "Seed:DemoUsers";
    private const string AdminDisplayName = "Administrator";
    private const string DemoOwnerDisplayName = "Demo Owner";

    public static async Task SeedAsync(IServiceProvider services)
    {
        RoleManager<IdentityRole> roleManager =
            services.GetRequiredService<RoleManager<IdentityRole>>();
        UserManager<ApplicationUser> userManager =
            services.GetRequiredService<UserManager<ApplicationUser>>();
        IConfiguration configuration = services.GetRequiredService<IConfiguration>();
        IHostEnvironment environment = services.GetRequiredService<IHostEnvironment>();
        ILogger logger = services.GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(IdentitySeeder));
        ApplicationDbContext context = services.GetRequiredService<ApplicationDbContext>();

        await EnsureRolesAsync(roleManager);
        await EnsureAdminAsync(userManager, configuration, logger);

        if (environment.IsDevelopment() && configuration.GetValue<bool>(DemoUsersKey))
        {
            await EnsureUserAsync(
                userManager, DemoOwnerEmail, DemoPassword, DemoOwnerDisplayName, RoleNames.User);
        }

        // Must run after the users above exist, so they get a world too.
        await EnsureUserWorldsAsync(context);
    }

    private static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (string roleName in new[] { RoleNames.User, RoleNames.Administrator })
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            IdentityResult result = await roleManager.CreateAsync(new IdentityRole(roleName));
            EnsureSucceeded(result, $"create role '{roleName}'");
        }
    }

    private static async Task EnsureAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        string? email = configuration[AdminEmailKey];
        string? password = configuration[AdminPasswordKey];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Admin account not seeded: set '{EmailKey}' and '{PasswordKey}' in user-secrets.",
                AdminEmailKey,
                AdminPasswordKey);
            return;
        }

        await EnsureUserAsync(
            userManager, email, password, AdminDisplayName, RoleNames.Administrator, RoleNames.User);
    }

    public static async Task RecoverAdminPasswordAsync(IServiceProvider services)
    {
        IConfiguration configuration = services.GetRequiredService<IConfiguration>();
        string? email = configuration[AdminEmailKey];
        string? password = configuration[AdminPasswordKey];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                $"Admin password recovery requires '{AdminEmailKey}' and '{AdminPasswordKey}'.");
        }

        UserManager<ApplicationUser> userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser admin = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("Admin password recovery requires an existing account.");
        if (!await userManager.IsInRoleAsync(admin, RoleNames.Administrator))
        {
            throw new InvalidOperationException("Admin password recovery requires an existing administrator.");
        }

        ApplicationDbContext context = services.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        string resetToken = await userManager.GeneratePasswordResetTokenAsync(admin);
        IdentityResult reset = await userManager.ResetPasswordAsync(admin, resetToken, password);
        EnsureSucceeded(reset, "recover the administrator password");
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            ActorId = "system:admin-password-recovery",
            SubjectUserId = admin.Id,
            Action = "account.administrator_password_recovered"
        });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder))
            .LogInformation("Administrator password recovery completed. Normal startup will not reset this password.");
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string displayName,
        params string[] roleNames)
    {
        ApplicationUser? user = await userManager.FindByEmailAsync(email);

        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName
            };

            IdentityResult created = await userManager.CreateAsync(user, password);
            EnsureSucceeded(created, $"create the account '{email}'");
        }

        foreach (string roleName in roleNames)
        {
            if (await userManager.IsInRoleAsync(user, roleName))
            {
                continue;
            }

            IdentityResult added = await userManager.AddToRoleAsync(user, roleName);
            EnsureSucceeded(added, $"add '{email}' to role '{roleName}'");
        }

        return user;
    }

    private static async Task EnsureUserWorldsAsync(ApplicationDbContext context)
    {
        List<ApplicationUser> usersWithoutWorld = await context.Users
            .Where(user => !context.Worlds.Any(world => world.OwnerId == user.Id))
            .ToListAsync();

        if (usersWithoutWorld.Count == 0)
        {
            return;
        }

        HashSet<string> existingSlugs = new(
            await context.Worlds.IgnoreQueryFilters().Select(world => world.Slug).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        foreach (ApplicationUser user in usersWithoutWorld)
        {
            string worldName = $"{user.DisplayName}'s World";
            World world = new()
            {
                Name = worldName,
                Slug = WorldSlug.CreateUnique(worldName, existingSlugs),
                OwnerId = user.Id,
                EntryTypes = DefaultEntryTypes.Create(),
                RelationshipTypes = DefaultRelationshipTypes.Create()
            };

            world.Members.Add(new WorldMember { UserId = user.Id, Role = WorldRole.Owner });
            context.Worlds.Add(world);
        }

        await context.SaveChangesAsync();
    }

    private static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (result.Succeeded)
        {
            return;
        }

        string errors = string.Join("; ", result.Errors.Select(e => e.Description));
        throw new InvalidOperationException($"Identity seeding failed to {action}: {errors}");
    }
}