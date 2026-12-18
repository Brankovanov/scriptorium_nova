using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryPublishingPermissionTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task CreateAsync_AuthorCannotPublishByTamperingWithForm()
    {
        int worldId;
        int entryTypeId;
        await using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            TestData.AddUser(setup, "author");
            World world = TestData.AddWorld(setup, "owner");
            TestData.AddMember(setup, world.Id, "author", WorldRole.Author);
            worldId = world.Id;
            entryTypeId = world.EntryTypes.Single(type => type.Name == "Faction").Id;
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            ICurrentUserService user = TestData.CurrentUser("author");
            EntryService service = new(context, user, new WorldAccessService(context, user));
            int entryId = await service.CreateAsync(new EntryFormViewModel
            {
                WorldId = worldId,
                EntryTypeId = entryTypeId,
                Name = "Author entry",
                Summary = "A valid summary.",
                IsPublished = true
            });

            Assert.False(context.Entries.Single(entry => entry.Id == entryId).IsPublished);
        }
    }

    [Fact]
    public async Task EditAsync_AuthorCannotPublishOrMovePublishedEntryIntoAnotherWorld()
    {
        int sourceWorldId;
        int targetWorldId;
        int sourceTypeId;
        int targetTypeId;
        int entryId;
        await using (ApplicationDbContext setup = factory.CreateContext())
        {
            TestData.AddUser(setup, "owner");
            TestData.AddUser(setup, "author");
            World source = TestData.AddWorld(setup, "owner", "Source world");
            World target = TestData.AddWorld(setup, "owner", "Target world");
            TestData.AddMember(setup, source.Id, "author", WorldRole.Author);
            TestData.AddMember(setup, target.Id, "author", WorldRole.Author);
            Entry published = TestData.AddEntry(setup, source.Id, "owner", "Published entry");
            published.IsPublished = true;
            setup.SaveChanges();
            sourceWorldId = source.Id;
            targetWorldId = target.Id;
            sourceTypeId = source.EntryTypes.Single(type => type.Name == "Faction").Id;
            targetTypeId = target.EntryTypes.Single(type => type.Name == "Faction").Id;
            entryId = published.Id;
        }

        await using (ApplicationDbContext context = factory.CreateContext())
        {
            ICurrentUserService user = TestData.CurrentUser("author");
            EntryService service = new(context, user, new WorldAccessService(context, user));
            Assert.True(await service.EditAsync(entryId, new EntryFormViewModel
            {
                WorldId = sourceWorldId,
                EntryTypeId = sourceTypeId,
                Name = "Published entry",
                Summary = "A valid summary.",
                IsPublished = false,
                RowVersion = context.Entries.Single(entry => entry.Id == entryId).RowVersion
            }));
            Assert.True(context.Entries.Single(entry => entry.Id == entryId).IsPublished);

            Assert.True(await service.EditAsync(entryId, new EntryFormViewModel
            {
                WorldId = targetWorldId,
                EntryTypeId = targetTypeId,
                Name = "Moved entry",
                Summary = "A valid summary.",
                IsPublished = true,
                RowVersion = context.Entries.Single(entry => entry.Id == entryId).RowVersion
            }));
            Entry moved = context.Entries.Single(entry => entry.Id == entryId);
            Assert.Equal(targetWorldId, moved.WorldId);
            Assert.False(moved.IsPublished);
        }
    }

    [Fact]
    public async Task CreateAsync_OwnerCanPublishEntry()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        int entryTypeId = world.EntryTypes.Single(type => type.Name == "Faction").Id;
        ICurrentUserService user = TestData.CurrentUser("owner");
        EntryService service = new(context, user, new WorldAccessService(context, user));

        int entryId = await service.CreateAsync(new EntryFormViewModel
        {
            WorldId = world.Id,
            EntryTypeId = entryTypeId,
            Name = "Published entry",
            Summary = "A valid summary.",
            IsPublished = true
        });

        Assert.True(context.Entries.Single(entry => entry.Id == entryId).IsPublished);
    }
}
