using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.WorldMembers;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class WorldMembershipViewTests : IAsyncLifetime
{
    private readonly TestViewRenderer renderer = new();
    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await renderer.DisposeAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorldDetails_OnlyOwnersSeeMemberManagement(bool canManage)
    {
        var model = new WorldDetailsViewModel { Id = 7, Name = "World", OwnerName = "Owner", CanManage = canManage };
        string html = await renderer.RenderAsync("/Views/Worlds/Details.cshtml", model, controllerName: "Worlds");
        Assert.Equal(canManage, html.Contains("Manage members", StringComparison.Ordinal));
        Assert.Equal(canManage, html.Contains("/Worlds/7/Activity", StringComparison.Ordinal));
        if (canManage) Assert.Contains("/Worlds/7/Members", html);
    }

    [Fact]
    public async Task Members_UsesProtectedWorldRoutesAndEncodesNames()
    {
        var model = new WorldMembersViewModel
        {
            WorldId = 7, WorldName = "<world>",
            Members = [new WorldMemberItem("owner", "Owner", "owner@test.local", WorldRole.Owner, true),
                new WorldMemberItem("member", "<member>", "member@test.local", WorldRole.Reader, false)],
            Invitations = [new WorldInvitationItem(3, 7, "World", "Guest", "guest@test.local", WorldRole.Author)]
        };
        string html = await renderer.RenderAsync("/Views/WorldMembers/Index.cshtml", model, controllerName: "WorldMembers", actionName: "Index");
        Assert.Contains("/Worlds/7/Members/Invite", html);
        Assert.Contains("/Worlds/7/Members/Role", html);
        Assert.Contains("/Worlds/7/Members/Revoke", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("&lt;world&gt;", html);
        Assert.Contains("&lt;member&gt;", html);
        Assert.DoesNotContain("<member>", html);
    }

    [Fact]
    public async Task TransferConfirmation_UsesProtectedPostAndEncodesNames()
    {
        var model = new TransferWorldOwnershipViewModel(7, "<world>", "member", "<member>");
        string html = await renderer.RenderAsync("/Views/WorldMembers/Transfer.cshtml", model, controllerName: "WorldMembers", actionName: "Transfer");
        Assert.Contains("/Worlds/7/Members/Transfer", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("&lt;world&gt;", html);
        Assert.Contains("&lt;member&gt;", html);
    }

    [Fact]
    public async Task Invitations_ShowProtectedAcceptAndDeclineActions()
    {
        var model = new List<WorldInvitationItem> { new(3, 7, "World", "Guest", null, WorldRole.Reader) };
        string html = await renderer.RenderAsync("/Views/WorldInvitations/Index.cshtml", model, controllerName: "WorldInvitations", actionName: "Index");
        Assert.Contains("/Invitations/3/Accept", html);
        Assert.Contains("/Invitations/3/Decline", html);
        Assert.Contains("__RequestVerificationToken", html);
    }
}
