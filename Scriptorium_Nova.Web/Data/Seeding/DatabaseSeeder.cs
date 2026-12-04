using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Seeding;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        IHostEnvironment environment = services.GetRequiredService<IHostEnvironment>();
        IConfiguration configuration = services.GetRequiredService<IConfiguration>();

        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("Seed:DemoUsers"))
        {
            return;
        }

        ApplicationDbContext context = services.GetRequiredService<ApplicationDbContext>();

        if (await context.Entries.AnyAsync())
        {
            return;
        }

        string? demoOwnerId = await context.Users
             .Where(user => user.Email == IdentitySeeder.DemoOwnerEmail)
             .Select(user => user.Id)
             .FirstOrDefaultAsync();

        // Prefer the demo owner's world; fall back to the lowest-id world.
        World? world = await context.Worlds
            .OrderByDescending(world => world.OwnerId == demoOwnerId)
            .ThenBy(world => world.Id)
            .FirstOrDefaultAsync();

        if (world == null)
        {
            return;
        }

        Dictionary<string, int> typeIds = await context.EntryTypes
            .AsNoTracking()
            .Where(type => type.WorldId == world.Id)
            .ToDictionaryAsync(type => type.NameNormalized, type => type.Id);
        string[] missingTypes = DefaultEntryTypes.Create()
            .Where(type => !typeIds.ContainsKey(type.NameNormalized))
            .Select(type => type.Name)
            .ToArray();

        if (missingTypes.Length > 0)
        {
            ILogger logger = services.GetRequiredService<ILoggerFactory>()
                .CreateLogger(nameof(DatabaseSeeder));
            logger.LogWarning("Demo entries not seeded: required entry types are missing: {EntryTypes}.",
                string.Join(", ", missingTypes));
            return;
        }

        int factionTypeId = typeIds[UniqueNameNormalizer.Normalize(DefaultEntryTypes.Faction)];
        int locationTypeId = typeIds[UniqueNameNormalizer.Normalize(DefaultEntryTypes.Location)];
        int characterTypeId = typeIds[UniqueNameNormalizer.Normalize(DefaultEntryTypes.Character)];
        int artifactTypeId = typeIds[UniqueNameNormalizer.Normalize(DefaultEntryTypes.Artifact)];
        int eventTypeId = typeIds[UniqueNameNormalizer.Normalize(DefaultEntryTypes.Event)];

        List<Entry> entries = new List<Entry>
        {
            new Entry
            {
                Name = "The Ashen Court",
                NameNormalized = "THE ASHEN COURT",
                Summary = "A secretive council that rules the northern marches from the shadows.",
                Details = "Founded after the collapse of the old kingdom, the Court trades in debts and favours rather than armies.",
                EntryTypeId = factionTypeId,
                Notes = new List<Note>
                {
                    new Note { Title = "Open question", Text = "Who funds the Court's couriers? Decide before the second arc." },
                    new Note { Title = "Rivalry", Text = "Natural enemy of the Salt Wardens because of the toll disputes." }
                }
            },
            new Entry
            {
                Name = "Salt Wardens",
                NameNormalized = "SALT WARDENS",
                Summary = "Coastal guild that controls every harbour toll on the western shore.",
                EntryTypeId = factionTypeId
            },
            new Entry
            {
                Name = "Hollow Spire",
                NameNormalized = "HOLLOW SPIRE",
                Summary = "A broken tower on the cliffs where the old maps say the sky was anchored.",
                Details = "Visible from three days away. Locals refuse to climb past the third landing.",
                EntryTypeId = locationTypeId,
                Notes = new List<Note>
                {
                    new Note { Title = "Atmosphere", Text = "Always wind, never birdsong. Use the silence as a warning sign." }
                }
            },
            new Entry
            {
                Name = "Port Vael",
                NameNormalized = "PORT VAEL",
                Summary = "Crowded harbour city where every faction keeps a quiet embassy.",
                EntryTypeId = locationTypeId
            },
            new Entry
            {
                Name = "Maren Duskwell",
                NameNormalized = "MAREN DUSKWELL",
                Summary = "A disgraced cartographer who knows where the Spire's missing floors went.",
                Details = "Maren sells copies of her maps to anyone, and never tells the same lie twice.",
                EntryTypeId = characterTypeId,
                Notes = new List<Note>
                {
                    new Note { Title = "Voice", Text = "Dry, precise, always correcting other people's directions." },
                    new Note { Title = "Secret", Text = "She drew the first map of the Spire from a dream, not a survey." },
                    new Note { Title = "Role", Text = "Guide character for the first act; leaves the party at Port Vael." }
                }
            },
            new Entry
            {
                Name = "Captain Orrin Vale",
                NameNormalized = "CAPTAIN ORRIN VALE",
                Summary = "Veteran Salt Warden captain with a quiet grudge against the Court.",
                EntryTypeId = characterTypeId
            },
            new Entry
            {
                Name = "The Lantern of Thessaly",
                NameNormalized = "THE LANTERN OF THESSALY",
                Summary = "A brass lantern that shows the last place its holder felt safe.",
                Details = "Its light is cold and does not cast shadows. Three known owners, all of whom disappeared.",
                EntryTypeId = artifactTypeId
            },
            new Entry
            {
                Name = "The Night of Open Doors",
                NameNormalized = "THE NIGHT OF OPEN DOORS",
                Summary = "The single night when every gate in Port Vael was found unlocked.",
                Details = "No theft was reported. The cause was never found.",
                EntryTypeId = eventTypeId,
                Notes = new List<Note>
                {
                    new Note { Title = "Theory", Text = "Possibly the Court testing how the city reacts to an absent guard." }
                }
            }
        };

        foreach (Entry entry in entries)
        {
            entry.WorldId = world.Id;
            entry.CreatedById = world.OwnerId;
            foreach (Note note in entry.Notes)
            {
                note.AuthorId = world.OwnerId;
            }
        }

        await context.Entries.AddRangeAsync(entries);
        await context.SaveChangesAsync();
    }
}