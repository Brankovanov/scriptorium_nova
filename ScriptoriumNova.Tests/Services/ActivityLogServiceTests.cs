using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class ActivityLogServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task WorldLog_OnlyCanonicalOwnerCanReadAndOnlyTheirWorldIsReturned()
    {
        await using var context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "member");
        TestData.AddMember(context, world.Id, "member", WorldRole.Author);
        World other = TestData.AddUserWithWorld(context, "other");
        context.ActivityLogEntries.AddRange(
            new ActivityLogEntry { WorldId = world.Id, ActorId = "owner", Action = "test" },
            new ActivityLogEntry { WorldId = other.Id, ActorId = "other", Action = "other" });
        await context.SaveChangesAsync();

        ActivityLogService Service(string id, bool admin = false)
        {
            var current = TestData.CurrentUser(id, admin);
            return new ActivityLogService(context, current, new WorldAccessService(context, current));
        }

        Assert.Equal("test", Assert.Single(await Service("owner").GetWorldAsync(world.Id)).Action);
        await Assert.ThrowsAsync<ForbiddenException>(() => Service("member").GetWorldAsync(world.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => Service("other", true).GetWorldAsync(world.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => Service("owner").GetGlobalAsync());
        Assert.Equal(2, (await Service("other", true).GetGlobalAsync()).Count);

        WorldMember member = await context.WorldMembers.SingleAsync(item => item.WorldId == world.Id && item.UserId == "member");
        member.Role = WorldRole.Owner;
        await context.SaveChangesAsync();
        await Assert.ThrowsAsync<ForbiddenException>(() => Service("member").GetWorldAsync(world.Id));
    }
}
