using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace ScriptoriumNova.Tests.Infrastructure;

public static class TestData
{
    public static World AddUserWithWorld(ApplicationDbContext context, string id, string? name = null)
    {
        AddUser(context, id);
        return AddWorld(context, id, name ?? "Test world");
    }

    public static ApplicationUser AddUser(ApplicationDbContext context, string id)
    {
        ApplicationUser user = new()
        {
            Id = id,
            UserName = $"{id}@test.local",
            Email = $"{id}@test.local",
            DisplayName = $"User {id}"
        };

        context.Users.Add(user);
        context.SaveChanges();

        return user;
    }

    public static World AddWorld(ApplicationDbContext context, string ownerId, string name = "Test world")
    {
        HashSet<string> existingSlugs = new(
            context.Worlds.Select(world => world.Slug).ToList(),
            StringComparer.OrdinalIgnoreCase);
        World world = new()
        {
            Name = name,
            Slug = WorldSlug.CreateUnique(name, existingSlugs),
            OwnerId = ownerId,
            EntryTypes = DefaultEntryTypes.Create()
        };
        world.Members.Add(new WorldMember { UserId = ownerId, Role = WorldRole.Owner });

        context.Worlds.Add(world);
        context.SaveChanges();

        return world;
    }

    public static void AddMember(ApplicationDbContext context, int worldId, string userId, WorldRole role)
    {
        context.WorldMembers.Add(new WorldMember { WorldId = worldId, UserId = userId, Role = role });
        context.SaveChanges();
    }

    public static Entry AddEntry(
        ApplicationDbContext context,
        int worldId,
        string userId,
        string name = "Test entry",
        int? entryTypeId = null,
        string summary = "A test summary")
    {
        Entry entry = new()
        {
            Name = name,
            Summary = summary,
            EntryTypeId = entryTypeId ?? context.EntryTypes.Single(type => type.WorldId == worldId && type.Name == DefaultEntryTypes.Faction).Id,
            WorldId = worldId,
            CreatedById = userId
        };

        context.Entries.Add(entry);
        context.SaveChanges();

        return entry;
    }

    public static ICurrentUserService CurrentUser(string userId, bool isAdministrator = false)
    {
        ICurrentUserService currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserId.Returns(userId);
        currentUser.GetRequiredUserId().Returns(userId);
        currentUser.IsInRole(RoleNames.Administrator).Returns(isAdministrator);

        return currentUser;
    }
}