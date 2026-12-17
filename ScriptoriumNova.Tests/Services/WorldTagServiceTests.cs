using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Tags;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class WorldTagServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static WorldTagService CreateService(ApplicationDbContext context, string userId)
    {
        var currentUser = TestData.CurrentUser(userId);
        return new WorldTagService(context, new WorldAccessService(context, currentUser));
    }

    [Theory]
    [InlineData(WorldRole.Reader)]
    [InlineData(WorldRole.Author)]
    [InlineData(WorldRole.Owner)]
    public async Task GetAllAsync_Member_ReturnsWorldTagsAndUsageCounts(WorldRole role)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner", "Visible world");
        if (role != WorldRole.Owner)
        {
            TestData.AddUser(context, "member");
            TestData.AddMember(context, world.Id, "member", role);
        }

        Entry first = TestData.AddEntry(context, world.Id, "owner", "First entry");
        Entry second = TestData.AddEntry(context, world.Id, "owner", "Second entry");
        Tag sharedTag = new() { WorldId = world.Id, Name = "Ancient" };
        Tag unusedTag = new() { WorldId = world.Id, Name = "Unused" };
        context.Tags.AddRange(sharedTag, unusedTag);
        await context.SaveChangesAsync();
        context.EntryTags.AddRange(
            new EntryTag { EntryId = first.Id, TagId = sharedTag.Id, WorldId = world.Id },
            new EntryTag { EntryId = second.Id, TagId = sharedTag.Id, WorldId = world.Id });

        World otherWorld = TestData.AddWorld(context, "owner", "Other world");
        Entry otherEntry = TestData.AddEntry(context, otherWorld.Id, "owner", "Other entry");
        Tag sameNameTag = new() { WorldId = otherWorld.Id, Name = "Ancient" };
        context.Tags.Add(sameNameTag);
        await context.SaveChangesAsync();
        context.EntryTags.Add(new EntryTag
        {
            EntryId = otherEntry.Id,
            TagId = sameNameTag.Id,
            WorldId = otherWorld.Id
        });
        await context.SaveChangesAsync();

        WorldTagIndexViewModel result = await CreateService(context, role == WorldRole.Owner ? "owner" : "member")
            .GetAllAsync(world.Id);

        Assert.Equal(world.Id, result.WorldId);
        Assert.Equal("Visible world", result.WorldName);
        WorldTagListItemViewModel tag = Assert.Single(result.Tags);
        Assert.Equal("Ancient", tag.Name);
        Assert.Equal(2, tag.EntryCount);
    }

    [Fact]
    public async Task GetAllAsync_NonMember_ThrowsNotFound()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "outsider");

        await Assert.ThrowsAsync<NotFoundException>(() => CreateService(context, "outsider").GetAllAsync(world.Id));
    }

    [Fact]
    public async Task GetAllAsync_UnknownWorld_ThrowsNotFound()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        TestData.AddUser(context, "member");

        await Assert.ThrowsAsync<NotFoundException>(() => CreateService(context, "member").GetAllAsync(999));
    }
}
