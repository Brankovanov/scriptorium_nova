using Microsoft.AspNetCore.Mvc.ModelBinding;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using Scriptorium_Nova.Web.ViewModels.Worlds;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class WorldEntryTypeViewTests : IAsyncLifetime
{
    private readonly TestViewRenderer renderer = new();
    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await renderer.DisposeAsync();

    [Theory]
    [InlineData(WorldRole.Reader)]
    [InlineData(WorldRole.Author)]
    [InlineData(WorldRole.Owner)]
    public async Task WorldDetails_OnlyOwnersSeeManagementLink(WorldRole role)
    {
        bool owner = role == WorldRole.Owner;
        var model = new WorldDetailsViewModel
        {
            Id = 7, Name = "Test world", OwnerName = "Owner", CanManage = owner,
            Role = role
        };
        string html = await renderer.RenderAsync("/Views/Worlds/Details.cshtml", model,
            controllerName: "Worlds");
        Assert.Equal(owner, html.Contains("Manage entry types", StringComparison.Ordinal));
        Assert.Equal(owner, html.Contains("Manage relationship types", StringComparison.Ordinal));
        if (owner)
        {
            Assert.Contains("/Worlds/7/EntryTypes", html);
            Assert.Contains("/Worlds/7/RelationshipTypes", html);
        }
    }

    [Theory]
    [InlineData("Create", "/Worlds/7/EntryTypes/Create")]
    [InlineData("Edit", "/Worlds/7/EntryTypes/9/Edit")]
    public async Task Form_UsesWorldRouteAndDisplaysErrors(string action, string expectedUrl)
    {
        var model = new EntryTypeFormViewModel { Id = 9, WorldId = 7, WorldName = "Test world", Name = "Spell" };
        var errors = new ModelStateDictionary();
        errors.AddModelError("Name", "Duplicate type in this world");
        string html = await renderer.RenderAsync($"/Views/WorldEntryTypes/{action}.cshtml", model, errors,
            controllerName: "WorldEntryTypes", actionName: action);
        Assert.True(html.Contains($"action=\"{expectedUrl}\"", StringComparison.Ordinal), html);
        Assert.Contains("Test world", html);
        Assert.Contains("Duplicate type in this world", html);
        Assert.Contains("value=\"Spell\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.DoesNotContain("name=\"WorldId\"", html);
        Assert.DoesNotContain("<select", html);
        Assert.Contains("/Worlds/7/EntryTypes", html);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Delete_OnlyOffersSubmitForUnusedTypes(int usage)
    {
        var model = new EntryTypeDeleteViewModel
        {
            Id = 9, WorldId = 7, WorldName = "Test world", Name = "Spell", EntriesCount = usage
        };
        string html = await renderer.RenderAsync("/Views/WorldEntryTypes/Delete.cshtml", model,
            controllerName: "WorldEntryTypes", actionName: "Delete");
        Assert.Equal(usage == 0, html.Contains("type=\"submit\"", StringComparison.Ordinal));
        if (usage == 0)
        {
            Assert.Contains("action=\"/Worlds/7/EntryTypes/9/Delete\"", html);
            Assert.Contains("__RequestVerificationToken", html);
        }
        else
        {
            Assert.Contains("Restore and reassign trashed entries", html);
            Assert.Contains("View entries", html);
        }
        Assert.Contains("/Worlds/7/EntryTypes", html);
    }

    [Fact]
    public async Task EmptyList_OffersCreateAndBackToWorld()
    {
        string html = await renderer.RenderAsync("/Views/WorldEntryTypes/Index.cshtml",
            new WorldEntryTypeIndexViewModel { WorldId = 7, WorldName = "Test world" },
            controllerName: "WorldEntryTypes", actionName: "Index");
        Assert.Contains("This world has no entry types", html);
        Assert.Contains("/Worlds/7/EntryTypes/Create", html);
        Assert.Contains("href=\"/worlds/7\"", html);
    }

    [Fact]
    public async Task List_UsesScopedLinksAndEncodesLabels()
    {
        var model = new WorldEntryTypeIndexViewModel
        {
            WorldId = 7,
            WorldName = "<script>world</script>",
            EntryTypes = [new EntryTypeListItemViewModel
            {
                Id = 9, Name = "<script>type</script>", Description = "<b>description</b>", EntriesCount = 3
            }]
        };
        string html = await renderer.RenderAsync("/Views/WorldEntryTypes/Index.cshtml", model,
            controllerName: "WorldEntryTypes", actionName: "Index");
        Assert.Contains("/Worlds/7/EntryTypes/9/Edit", html);
        Assert.Contains("/Worlds/7/EntryTypes/9/Delete", html);
        Assert.Contains("3 entries", html);
        Assert.Contains("&lt;script&gt;world&lt;/script&gt;", html);
        Assert.Contains("&lt;script&gt;type&lt;/script&gt;", html);
        Assert.Contains("&lt;b&gt;description&lt;/b&gt;", html);
        Assert.DoesNotContain("<script>", html);
    }
}
