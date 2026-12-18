using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Comments;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class CommentServiceTests : IDisposable
{
    private readonly TestDbFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static CommentService Service(ApplicationDbContext context, string userId) =>
        new(context, TestData.CurrentUser(userId));

    [Fact]
    public async Task ReadersCanCommentAndDeleteTheirOwnButNotOthers()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "other-reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        TestData.AddMember(context, world.Id, "other-reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        await Service(context, "reader").AddAsync(new CommentFormViewModel { EntryId = entry.Id, Text = "  Hello <script>  " });
        Comment saved = await context.Comments.SingleAsync();
        Assert.Equal("Hello <script>", saved.Text);
        Assert.Equal("reader", saved.AuthorId);
        Assert.Null(await Service(context, "other-reader").DeleteAsync(saved.Id));

        ICurrentUserService reader = TestData.CurrentUser("reader");
        var details = await new EntryService(context, reader, new WorldAccessService(context, reader)).GetDetailsAsync(entry.Id);
        Assert.True(Assert.Single(details!.Comments).CanDelete);
        Assert.Equal(entry.Id, await Service(context, "reader").DeleteAsync(saved.Id));
        Assert.Empty(await context.Comments.ToListAsync());
    }

    [Fact]
    public async Task OwnerCanDeleteAnyCommentButAuthorsAndOutsidersCannot()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddUser(context, "author");
        TestData.AddUser(context, "outsider");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        TestData.AddMember(context, world.Id, "author", WorldRole.Author);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        await Service(context, "reader").AddAsync(new CommentFormViewModel { EntryId = entry.Id, Text = "Reader comment" });
        int id = (await context.Comments.SingleAsync()).Id;
        Assert.Null(await Service(context, "author").DeleteAsync(id));
        Assert.Null(await Service(context, "outsider").DeleteAsync(id));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(context, "outsider").AddAsync(
            new CommentFormViewModel { EntryId = entry.Id, Text = "No access" }));
        Assert.Equal(entry.Id, await Service(context, "owner").DeleteAsync(id));
        ActivityLogEntry log = Assert.Single(await context.ActivityLogEntries.ToListAsync());
        Assert.Equal(("comment.deleted", world.Id, "owner", "reader"), (log.Action, log.WorldId, log.ActorId, log.SubjectUserId));
    }

    [Fact]
    public async Task RemovedMemberCannotReadAddOrDeleteTheirComment()
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        TestData.AddUser(context, "reader");
        TestData.AddMember(context, world.Id, "reader", WorldRole.Reader);
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        await Service(context, "reader").AddAsync(new CommentFormViewModel { EntryId = entry.Id, Text = "Comment" });
        int id = (await context.Comments.SingleAsync()).Id;
        context.WorldMembers.Remove(await context.WorldMembers.SingleAsync(member => member.UserId == "reader"));
        await context.SaveChangesAsync();
        ICurrentUserService reader = TestData.CurrentUser("reader");
        Assert.Null(await new EntryService(context, reader, new WorldAccessService(context, reader)).GetDetailsAsync(entry.Id));
        Assert.Null(await Service(context, "reader").DeleteAsync(id));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(context, "reader").AddAsync(
            new CommentFormViewModel { EntryId = entry.Id, Text = "No access" }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2001)]
    public async Task InvalidTextIsRejectedAtServiceBoundary(int length)
    {
        await using ApplicationDbContext context = factory.CreateContext();
        World world = TestData.AddUserWithWorld(context, "owner");
        Entry entry = TestData.AddEntry(context, world.Id, "owner");
        await Assert.ThrowsAsync<InvalidCommentException>(() => Service(context, "owner").AddAsync(
            new CommentFormViewModel { EntryId = entry.Id, Text = new string('x', length) }));
        Assert.Empty(await context.Comments.ToListAsync());
    }
}
