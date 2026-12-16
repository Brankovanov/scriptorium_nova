using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Seeding;

public static class RelationshipTypeSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        ApplicationDbContext context = services.GetRequiredService<ApplicationDbContext>();
        List<World> worlds = await context.Worlds
            .Include(world => world.RelationshipTypes)
            .ToListAsync();

        bool changed = false;
        foreach (World world in worlds)
        {
            if (world.RelationshipTypes.Count > 0)
            {
                continue;
            }

            foreach (RelationshipType type in DefaultRelationshipTypes.Create())
            {
                type.WorldId = world.Id;
                world.RelationshipTypes.Add(type);
                changed = true;
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync();
        }
    }
}
