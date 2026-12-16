using Scriptorium_Nova.Web.ViewModels.RelationshipTypes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class WorldRelationshipTypeViewTests : IAsyncLifetime
{
    private readonly TestViewRenderer renderer = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await renderer.DisposeAsync();

    [Fact]
    public async Task CreateForm_UsesWorldRouteAndExplainsEmptyAllowedTypeSets()
    {
        RelationshipTypeFormViewModel model = new()
        {
            WorldId = 7,
            WorldName = "Test world",
            EntryTypes = [new RelationshipEntryTypeOptionViewModel { Id = 4, Name = "Faction" }]
        };

        string html = await renderer.RenderAsync("/Views/WorldRelationshipTypes/Create.cshtml", model,
            controllerName: "WorldRelationshipTypes", actionName: "Create");

        Assert.Contains("action=\"/Worlds/7/RelationshipTypes/Create\"", html);
        Assert.Contains("Faction", html);
        Assert.Contains("Leave empty to allow any source entry type", html);
        Assert.Contains("Leave empty to allow any target entry type", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.DoesNotContain("name=\"WorldId\"", html);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public async Task DeleteOnlyOffersSubmitWhenTypeIsUnused(int relationshipsCount, bool canDelete)
    {
        RelationshipTypeDeleteViewModel model = new()
        {
            Id = 9,
            WorldId = 7,
            WorldName = "Test world",
            Name = "based in",
            RelationshipsCount = relationshipsCount
        };

        string html = await renderer.RenderAsync("/Views/WorldRelationshipTypes/Delete.cshtml", model,
            controllerName: "WorldRelationshipTypes", actionName: "Delete");

        Assert.Equal(canDelete, html.Contains("type=\"submit\"", StringComparison.Ordinal));
        if (canDelete)
        {
            Assert.Contains("action=\"/Worlds/7/RelationshipTypes/9/Delete\"", html);
            Assert.Contains("__RequestVerificationToken", html);
        }
        else
        {
            Assert.Contains("Remove those relationships", html);
        }
    }

    [Fact]
    public async Task ListShowsAnyForUnrestrictedTypesAndEncodesNames()
    {
        WorldRelationshipTypeIndexViewModel model = new()
        {
            WorldId = 7,
            WorldName = "<script>world</script>",
            RelationshipTypes =
            [
                new RelationshipTypeListItemViewModel
                {
                    Id = 9,
                    Name = "<script>relation</script>",
                    SourceEntryTypeNames = [],
                    TargetEntryTypeNames = ["Location"]
                }
            ]
        };

        string html = await renderer.RenderAsync("/Views/WorldRelationshipTypes/Index.cshtml", model,
            controllerName: "WorldRelationshipTypes", actionName: "Index");

        Assert.Contains("Any", html);
        Assert.Contains("Location", html);
        Assert.Contains("&lt;script&gt;world&lt;/script&gt;", html);
        Assert.Contains("&lt;script&gt;relation&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>", html);
    }
}
