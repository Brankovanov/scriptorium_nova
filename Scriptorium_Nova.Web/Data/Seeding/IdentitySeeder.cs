using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Seeding;

public static class IdentitySeeder
{
    private const string AdminEmailKey = "Seed:AdminEmail";
    private const string AdminPasswordKey = "Seed:AdminPassword";
    private const string AdminDisplayName = "Administrator";

    public static async Task SeedAsync(IServiceProvider services)
    {
        RoleManager<IdentityRole> roleManager =
            services.GetRequiredService<RoleManager<IdentityRole>>();
        UserManager<ApplicationUser> userManager =
            services.GetRequiredService<UserManager<ApplicationUser>>();
        IConfiguration configuration = services.GetRequiredService<IConfiguration>();
        ILogger logger = services.GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(IdentitySeeder));
        ApplicationDbContext context = services.GetRequiredService<ApplicationDbContext>();

        await EnsureRolesAsync(roleManager);
        await EnsureAdminAsync(userManager, configuration, logger);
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

        ApplicationUser? admin = await userManager.FindByEmailAsync(email);

        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = AdminDisplayName
            };

            IdentityResult created = await userManager.CreateAsync(admin, password);
            EnsureSucceeded(created, "create the admin account");
        }

        foreach (string roleName in new[] { RoleNames.Administrator, RoleNames.User })
        {
            if (await userManager.IsInRoleAsync(admin, roleName))
            {
                continue;
            }

            IdentityResult added = await userManager.AddToRoleAsync(admin, roleName);
            EnsureSucceeded(added, $"add the admin to role '{roleName}'");
        }

        }

        private static async Task EnsureUserWorldsAsync(ApplicationDbContext context)
        {
            List<ApplicationUser> users = await context.Users.ToListAsync();
            foreach (ApplicationUser user in users)
            {
                if (await context.Worlds.AnyAsync(world => world.OwnerId == user.Id))
                {
                    continue;
                }

                World world = new()
                {
                    Name = $"{user.DisplayName}'s World",
                    OwnerId = user.Id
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