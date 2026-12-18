using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Data;

public class AuditableEntityTests : IDisposable
{
    private const string UserId = "user-1";

    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private (int EntryId, int WorldId) SeedEntry()
    {
        using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, UserId);
        World world = TestData.AddWorld(context, UserId);
        Entry entry = TestData.AddEntry(context, world.Id, UserId);

        return (entry.Id, world.Id);
    }

    [Fact]
    public async Task SaveChanges_AddedEntry_HasCreatedOnAndNoModifiedOn()
    {
        DateTime before = DateTime.UtcNow;
        int id;

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            TestData.AddUser(context, UserId);
            World world = TestData.AddWorld(context, UserId);
            id = TestData.AddEntry(context, world.Id, UserId).Id;
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        Entry saved = await verify.Entries.FindAsync(id) ?? throw new InvalidOperationException();

        Assert.True(saved.CreatedOn >= before);
        Assert.Null(saved.ModifiedOn);
    }

    [Fact]
    public async Task SaveChangesAsync_EditedEntry_SetsModifiedOn()
    {
        (int id, _) = SeedEntry();
        DateTime before = DateTime.UtcNow;

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            Entry entry = await context.Entries.FindAsync(id) ?? throw new InvalidOperationException();
            entry.Summary = "A changed summary";
            await context.SaveChangesAsync();
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        Entry saved = await verify.Entries.FindAsync(id) ?? throw new InvalidOperationException();

        Assert.NotNull(saved.ModifiedOn);
        Assert.True(saved.ModifiedOn >= before);
    }

    [Fact]
    public void SaveChanges_EditedEntry_SetsModifiedOnForSyncOverload()
    {
        (int id, _) = SeedEntry();

        using (ApplicationDbContext context = factory.CreateContext())
        {
            Entry entry = context.Entries.Find(id)!;
            entry.Name = "Renamed entry";
            context.SaveChanges();
        }

        using ApplicationDbContext verify = factory.CreateContext();
        Assert.NotNull(verify.Entries.Find(id)!.ModifiedOn);
    }

    [Fact]
    public async Task SaveChangesAsync_NothingChanged_LeavesModifiedOnNull()
    {
        (int id, _) = SeedEntry();

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            _ = await context.Entries.FindAsync(id);
            await context.SaveChangesAsync();
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        Assert.Null((await verify.Entries.FindAsync(id))!.ModifiedOn);
    }

    [Fact]
    public async Task SaveChangesAsync_DetachedUpdate_DoesNotOverwriteCreatedOn()
    {
        (int id, int worldId) = SeedEntry();

        DateTime originalCreatedOn;
        Guid originalRowVersion;
        await using (ApplicationDbContext read = factory.CreateContext())
        {
            Entry existing = (await read.Entries.FindAsync(id))!;
            originalCreatedOn = existing.CreatedOn;
            originalRowVersion = existing.RowVersion;
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            Entry detached = new()
            {
                Id = id,
                Name = "Detached edit",
                Summary = "A test summary",
                EntryTypeId = 1,
                WorldId = worldId,
                CreatedById = UserId,
                CreatedOn = DateTime.UtcNow.AddYears(-5),
                RowVersion = originalRowVersion
            };

            context.Update(detached);
            await context.SaveChangesAsync();
        }

        await using ApplicationDbContext verify = factory.CreateContext();
        Entry saved = (await verify.Entries.FindAsync(id))!;

        Assert.Equal(originalCreatedOn, saved.CreatedOn);
        Assert.Equal("Detached edit", saved.Name);
        Assert.NotNull(saved.ModifiedOn);
    }
}