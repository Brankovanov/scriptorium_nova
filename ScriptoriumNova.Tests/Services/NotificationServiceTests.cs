using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Comments;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class NotificationServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();
    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task CommentsNotifyOtherMembersAndRespectRemovalAndTrash()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "outsider");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        await new CommentService(context, TestData.CurrentUser("reader")).AddAsync(new CommentFormViewModel { EntryId = entry.Id, Text = "Hello" });
        var owner = new NotificationService(context, TestData.CurrentUser("owner"));
        var reader = new NotificationService(context, TestData.CurrentUser("reader"));
        var outsider = new NotificationService(context, TestData.CurrentUser("outsider"));
        var notification = Assert.Single(await owner.GetMineAsync());
        Assert.Equal(NotificationKind.CommentAdded, notification.Kind);
        Assert.Equal(entry.Id, notification.EntryId);
        Assert.Empty(await reader.GetMineAsync());
        Assert.Empty(await outsider.GetMineAsync());
        Assert.False(await outsider.MarkReadAsync(notification.Id));
        Assert.True(await owner.MarkReadAsync(notification.Id));
        Assert.True(Assert.Single(await owner.GetMineAsync()).IsRead);
        entry.DeletedOn = DateTime.UtcNow;
        await context.SaveChangesAsync();
        Assert.Empty(await owner.GetMineAsync());
        entry.DeletedOn = null;
        await context.SaveChangesAsync();
        context.WorldMembers.Remove(await context.WorldMembers.SingleAsync(member => member.UserId == "owner"));
        await context.SaveChangesAsync();
        Assert.Empty(await owner.GetMineAsync());
    }

    [Fact]
    public async Task NotificationFailureRollsBackComment()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_notification BEFORE INSERT ON Notifications BEGIN SELECT RAISE(ABORT, 'notification rejected'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => new CommentService(context, TestData.CurrentUser("reader"))
            .AddAsync(new CommentFormViewModel { EntryId = entry.Id, Text = "Hello" }));
        context.ChangeTracker.Clear();
        Assert.Empty(await context.Comments.ToListAsync());
        Assert.Empty(await context.Notifications.ToListAsync());
    }
}
