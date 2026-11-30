using Microsoft.AspNetCore.Identity;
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
        ILogger logger = services.GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(IdentitySeeder));

        await EnsureRolesAsync(roleManager);
        await EnsureAdminAsync(userManager, configuration, logger);

        if (configuration.GetValue<bool>(DemoUsersKey))
        {
            await EnsureUserAsync(
                userManager, DemoOwnerEmail, DemoPassword, DemoOwnerDisplayName, RoleNames.User);
        }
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

    private static async Task EnsureUserAsync(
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