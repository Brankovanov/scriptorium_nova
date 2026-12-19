using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;

namespace ScriptoriumNova.Tests.Data;

public sealed class LocalDbTheoryAttribute : TheoryAttribute
{
    public LocalDbTheoryAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("SCRIPTORIUM_NOVA_RUN_SQLSERVER_TESTS"),
                "true", StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Set SCRIPTORIUM_NOVA_RUN_SQLSERVER_TESTS=true to run SQL Server LocalDB tests.";
        }
    }
}

public sealed class WorldOwnedEntryTypeMigrationTests
{
    [LocalDbTheory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "SqlServer")]
    public async Task Migration_PreservesWorldContentAndHandlesEmptyDatabase(bool populated)
    {
        string databaseName = $"ScriptoriumNova_MigrationTest_{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(
            $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;"));
        services.AddDefaultIdentity<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        try
        {
            await context.GetService<IMigrator>().MigrateAsync("20261203171758_AddNormalizedUniqueNameColumns");
            if (populated)
            {
                await context.Database.ExecuteSqlRawAsync("""
                    INSERT INTO [AspNetUsers] ([Id], [DisplayName], [EmailConfirmed], [PhoneNumberConfirmed],
                        [TwoFactorEnabled], [LockoutEnabled], [AccessFailedCount])
                    VALUES ('migration-owner', 'Migration Owner', 0, 0, 0, 0, 0);

                    SET IDENTITY_INSERT [Worlds] ON;
                    INSERT INTO [Worlds] ([Id], [Name], [OwnerId], [CreatedOn])
                    VALUES (101, 'First world', 'migration-owner', '2026-01-01'),
                           (102, 'Second world', 'migration-owner', '2026-01-01');
                    SET IDENTITY_INSERT [Worlds] OFF;

                    UPDATE [EntryTypes] SET [Name] = 'Guild', [NameNormalized] = 'GUILD',
                        [Description] = 'Existing customization' WHERE [Id] = 1;
                    SET IDENTITY_INSERT [EntryTypes] ON;
                    INSERT INTO [EntryTypes] ([Id], [Name], [NameNormalized], [Description])
                    VALUES (20, 'Spell', 'SPELL', 'Custom type');
                    SET IDENTITY_INSERT [EntryTypes] OFF;

                    SET IDENTITY_INSERT [Entries] ON;
                    INSERT INTO [Entries] ([Id], [Name], [NameNormalized], [Summary], [Details],
                        [WorldId], [EntryTypeId], [CreatedById], [CreatedOn])
                    VALUES (201, 'First entry', 'FIRST ENTRY', 'Original summary', 'Original details',
                            101, 1, 'migration-owner', '2026-01-01'),
                           (202, 'Second entry', 'SECOND ENTRY', 'Other summary', NULL,
                            102, 20, 'migration-owner', '2026-01-01');
                    SET IDENTITY_INSERT [Entries] OFF;

                    INSERT INTO [Notes] ([EntryId], [AuthorId], [Title], [Text], [CreatedOn])
                    VALUES (201, 'migration-owner', 'Original note', 'Original note text', '2026-01-01');
                    """);
            }

            await context.Database.MigrateAsync();
            await context.Database.MigrateAsync();
            Assert.False(context.Database.HasPendingModelChanges());

            if (!populated)
            {
                Assert.Empty(await context.EntryTypes.ToListAsync());
                Assert.Empty(await context.Worlds.ToListAsync());
                return;
            }

            List<World> worlds = await context.Worlds.OrderBy(world => world.Id).ToListAsync();
            Assert.Equal(new[] { "world-101", "world-102" }, worlds.Select(world => world.Slug));
            Assert.All(worlds, world => Assert.Equal(WorldVisibility.Private, world.Visibility));
            Assert.All(worlds, world => Assert.Null(world.ShareToken));
            Assert.All(worlds, world => Assert.Null(world.AllowedOrigins));
            Assert.All(await context.Entries.ToListAsync(), entry => Assert.False(entry.IsPublished));

            List<EntryRevision> revisions = await context.EntryRevisions.OrderBy(revision => revision.EntryId).ToListAsync();
            Assert.Equal(2, revisions.Count);
            Assert.All(revisions, revision => Assert.True(revision.IsBaseline));
            Assert.All(revisions, revision => Assert.Null(revision.AuthorId));
            Assert.Equal((201, 101, "First entry", "Original summary", "Original details", EntryStatus.Draft),
                (revisions[0].EntryId, revisions[0].WorldId, revisions[0].Name, revisions[0].Summary, revisions[0].Details, revisions[0].Status));
            Assert.Equal((202, 102, "Second entry", "Other summary", null, EntryStatus.Draft),
                (revisions[1].EntryId, revisions[1].WorldId, revisions[1].Name, revisions[1].Summary, revisions[1].Details, revisions[1].Status));
            Assert.All(revisions, revision => Assert.InRange(revision.RecordedOn, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(1)));

            Assert.Equal(12, await context.EntryTypes.CountAsync());
            Assert.Equal(6, await context.EntryTypes.CountAsync(type => type.WorldId == 101));
            Assert.Equal(6, await context.EntryTypes.CountAsync(type => type.WorldId == 102));
            Assert.Equal(2, await context.EntryTypes.CountAsync(type => type.Name == "Guild" &&
                type.Description == "Existing customization"));
            Assert.Equal(2, await context.EntryTypes.CountAsync(type => type.Name == "Spell" &&
                type.Description == "Custom type"));

            Entry first = await context.Entries.Include(entry => entry.EntryType)
                .Include(entry => entry.Notes).SingleAsync(entry => entry.Id == 201);
            Assert.Equal(101, first.EntryType.WorldId);
            Assert.Equal("Guild", first.EntryType.Name);
            Assert.Equal("Original summary", first.Summary);
            Assert.Equal("Original details", first.Details);
            Assert.Equal(new DateTime(2026, 1, 1), first.CreatedOn);
            Assert.Equal("Original note text", Assert.Single(first.Notes).Text);
            Entry second = await context.Entries.Include(entry => entry.EntryType)
                .SingleAsync(entry => entry.Id == 202);
            Assert.Equal(102, second.EntryType.WorldId);
            Assert.Equal("Spell", second.EntryType.Name);

            context.EntryMedia.Add(new EntryMedia
            {
                EntryId = 201, WorldId = 101, UploadedById = "migration-owner",
                OriginalFileName = "test.png", StoredFileName = "test.png", ThumbnailFileName = "thumb.png",
                ContentType = "image/png", SizeBytes = 1, Width = 1, Height = 1,
                ThumbnailWidth = 1, ThumbnailHeight = 1
            });
            await context.SaveChangesAsync();

            await context.Database.ExecuteSqlRawAsync("DELETE FROM [Worlds] WHERE [Id] = 101;");
            context.ChangeTracker.Clear();
            Assert.Empty(await context.EntryMedia.ToListAsync());
            Assert.Equal(6, await context.EntryTypes.CountAsync());
            Assert.Equal(202, (await context.Entries.SingleAsync()).Id);
            Assert.Empty(await context.Notes.ToListAsync());
            Assert.Equal(202, (await context.EntryRevisions.SingleAsync()).EntryId);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }
}
