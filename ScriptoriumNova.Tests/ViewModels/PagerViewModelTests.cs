using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Shared;

namespace ScriptoriumNova.Tests.ViewModels;

public class PagerViewModelTests
{
    [Theory]
    [InlineData(1, 1, "1")]
    [InlineData(2, 4, "1,2,3,4")]
    [InlineData(1, 3, "1,2,3")]
    [InlineData(1, 10, "1,2,3,...,10")]
    [InlineData(3, 10, "1,2,3,4,5,...,10")]
    [InlineData(5, 10, "1,...,3,4,5,6,7,...,10")]
    [InlineData(10, 10, "1,...,8,9,10")]
    public void PageNumbers_ShowAWindowAroundTheCurrentPage(int page, int totalPages, string expected)
    {
        PagerViewModel pager = new() { Page = page, TotalPages = totalPages, Controller = "Entries" };

        string actual = string.Join(",", pager.PageNumbers().Select(number => number?.ToString() ?? "..."));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void RouteDataFor_KeepsFiltersAndSetsThePage()
    {
        PagerViewModel pager = new()
        {
            Page = 1,
            TotalPages = 3,
            Controller = "Entries",
            RouteValues = new Dictionary<string, string> { ["searchTerm"] = "north", ["sort"] = "Newest" }
        };

        Dictionary<string, string> data = pager.RouteDataFor(3);

        Assert.Equal("north", data["searchTerm"]);
        Assert.Equal("Newest", data["sort"]);
        Assert.Equal("3", data["page"]);
        Assert.False(pager.RouteValues.ContainsKey("page"));
    }
}

public class EntryIndexViewModelTests
{
    [Fact]
    public void PagerRouteValues_WithoutFilters_IsEmpty()
    {
        EntryIndexViewModel model = new();

        Assert.Empty(model.PagerRouteValues());
    }

    [Fact]
    public void PagerRouteValues_IncludesOnlyActiveFilters()
    {
        EntryIndexViewModel model = new()
        {
            SearchTerm = "  north  ",
            Tag = "  ancient ",
            Status = EntryStatus.Canon,
            EntryTypeId = 3,
            WorldId = 7,
            Sort = EntrySortOrder.Newest
        };

        IReadOnlyDictionary<string, string> values = model.PagerRouteValues();

        Assert.Equal("north", values["searchTerm"]);
        Assert.Equal("ancient", values["tag"]);
        Assert.Equal("Canon", values["status"]);
        Assert.Equal("3", values["entryTypeId"]);
        Assert.Equal("7", values["worldId"]);
        Assert.Equal("Newest", values["sort"]);
    }

    [Fact]
    public void PagerRouteValues_PreservesExplicitAllWorldsSelection()
    {
        EntryIndexViewModel model = new() { AllWorlds = true };

        IReadOnlyDictionary<string, string> values = model.PagerRouteValues();

        Assert.Equal("true", values["allWorlds"]);
        Assert.DoesNotContain("worldId", values.Keys);
    }
}
