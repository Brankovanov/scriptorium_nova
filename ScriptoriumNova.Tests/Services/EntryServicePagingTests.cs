using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class EntryServicePagingTests : IDisposable
{
	private const string UserId = "paging-user";

	private readonly TestDbFactory factory = new();

	public void Dispose() => factory.Dispose();

	private static EntryService CreateService(ApplicationDbContext context) =>
		new(context, TestData.CurrentUser(UserId), new WorldAccessService(context, TestData.CurrentUser(UserId)));

	private static Entry NewEntry(World world, string name, string ownerId = UserId, DateTime? createdOn = null) => new()
	{
		Name = name,
		Summary = "A test summary",
		EntryTypeId = world.EntryTypes.Single(type => type.Name == "Faction").Id,
		WorldId = world.Id,
		CreatedById = ownerId,
		CreatedOn = createdOn ?? DateTime.UtcNow
	};

	private static void AddNumbered(ApplicationDbContext context, World world, string prefix, int count)
	{
		for (int number = 1; number <= count; number++)
		{
			context.Entries.Add(NewEntry(world, $"{prefix} {number:D2}"));
		}

		context.SaveChanges();
	}

	[Fact]
	public async Task GetPagedAsync_FirstPage_ReturnsPageSizeItemsAndTotals()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 14);

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { PageSize = 6 });

		Assert.Equal(6, result.Items.Count);
		Assert.Equal(14, result.TotalCount);
		Assert.Equal(3, result.TotalPages);
		Assert.Equal(1, result.Page);
		Assert.Equal("Entry 01", result.Items.First().Name);
		Assert.Equal("Entry 06", result.Items.Last().Name);
	}

	[Fact]
	public async Task GetPagedAsync_LastPage_ReturnsTheRemainder()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 14);

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { PageSize = 6, Page = 3 });

		Assert.Equal(new[] { "Entry 13", "Entry 14" }, result.Items.Select(e => e.Name));
		Assert.False(result.HasNext);
	}

	[Fact]
	public async Task GetPagedAsync_PagePastTheEnd_ReturnsTheLastPage()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 14);

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { PageSize = 6, Page = 99 });

		Assert.Equal(3, result.Page);
		Assert.Equal(2, result.Items.Count);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-5)]
	public async Task GetPagedAsync_PageBelowOne_ReturnsTheFirstPage(int page)
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 8);

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { PageSize = 6, Page = page });

		Assert.Equal(1, result.Page);
		Assert.Equal("Entry 01", result.Items.First().Name);
	}

	[Fact]
	public async Task GetPagedAsync_NoResults_ReturnsAnEmptyFirstPage()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 3);

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { SearchTerm = "nothing like this" });

		Assert.Empty(result.Items);
		Assert.Equal(0, result.TotalCount);
		Assert.Equal(0, result.TotalPages);
		Assert.Equal(1, result.Page);
	}

	[Fact]
	public async Task GetPagedAsync_PageSizeAboveTheMaximum_IsClamped()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 3);

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { PageSize = 100000 });

		Assert.Equal(Paging.MaxPageSize, result.PageSize);
	}

	[Fact]
	public async Task GetPagedAsync_Filter_CountsOnlyMatchingEntries()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "North", 7);
		AddNumbered(context, world, "South", 3);

		PagedResult<EntryListItemViewModel> result = await CreateService(context)
			.GetPagedAsync(new EntryQuery { SearchTerm = " north ", PageSize = 5 });

		Assert.Equal(7, result.TotalCount);
		Assert.Equal(2, result.TotalPages);
		Assert.Equal(5, result.Items.Count);
	}

	[Fact]
	public async Task GetPagedAsync_SearchWildcards_AreMatchedLiterallyInNameAndSummary()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		Entry nameMatch = NewEntry(world, "Fifty% Rule");
		Entry summaryMatch = NewEntry(world, "Summary match");
		summaryMatch.Summary = "A literal percent % appears here.";
		context.Entries.AddRange(nameMatch, summaryMatch, NewEntry(world, "Fifty Rule"));
		context.SaveChanges();

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { SearchTerm = "%" });

		Assert.Equal(new[] { "Fifty% Rule", "Summary match" }, result.Items.Select(e => e.Name));
	}

	[Fact]
	public async Task GetPagedAsync_SearchTerm_MatchesSummaryCaseInsensitively()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		Entry matching = NewEntry(world, "Unrelated name");
		matching.Summary = "A moonstone found beneath the old tower.";
		context.Entries.AddRange(matching, NewEntry(world, "No summary match"));
		context.SaveChanges();

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { SearchTerm = " MOONSTONE " });

		Assert.Equal(new[] { "Unrelated name" }, result.Items.Select(e => e.Name));
	}

	[Fact]
	public async Task GetPagedAsync_FiltersByTagAndStatusTogether()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		Tag ancientTag = new() { WorldId = world.Id, Name = "Ancient" };
		Entry canonWithTag = NewEntry(world, "Matching canon");
		canonWithTag.Status = EntryStatus.Canon;
		canonWithTag.EntryTags.Add(new EntryTag { Tag = ancientTag, WorldId = world.Id });
		Entry draftWithTag = NewEntry(world, "Matching draft");
		draftWithTag.EntryTags.Add(new EntryTag { Tag = ancientTag, WorldId = world.Id });
		Entry canonWithoutTag = NewEntry(world, "Other canon");
		canonWithoutTag.Status = EntryStatus.Canon;
		context.Entries.AddRange(canonWithTag, draftWithTag, canonWithoutTag);
		context.SaveChanges();

		PagedResult<EntryListItemViewModel> result = await CreateService(context).GetPagedAsync(new EntryQuery
		{
			Tag = "  ancient ",
			Status = EntryStatus.Canon
		});

		Assert.Equal("Matching canon", Assert.Single(result.Items).Name);
		Assert.Equal(1, result.TotalCount);
	}

	[Fact]
	public async Task GetPagedAsync_NewestSort_OrdersByCreationDateDescending()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		DateTime now = DateTime.UtcNow;
		context.Entries.AddRange(
			NewEntry(world, "Oldest", createdOn: now.AddDays(-3)),
			NewEntry(world, "Newest", createdOn: now.AddDays(-1)),
			NewEntry(world, "Middle", createdOn: now.AddDays(-2)));
		context.SaveChanges();

		PagedResult<EntryListItemViewModel> result =
			await CreateService(context).GetPagedAsync(new EntryQuery { Sort = EntrySortOrder.Newest });

		Assert.Equal(new[] { "Newest", "Middle", "Oldest" }, result.Items.Select(e => e.Name));
	}

	[Fact]
	public async Task GetPagedAsync_OtherUsersEntries_AreNeitherListedNorCounted()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World ownWorld = TestData.AddUserWithWorld(context, UserId);
		World otherWorld = TestData.AddUserWithWorld(context, "someone-else");
		AddNumbered(context, ownWorld, "Mine", 2);
		AddNumbered(context, otherWorld, "Theirs", 5);

		PagedResult<EntryListItemViewModel> result = await CreateService(context).GetPagedAsync(new EntryQuery());

		Assert.Equal(2, result.TotalCount);
		Assert.All(result.Items, item => Assert.StartsWith("Mine", item.Name));
	}

	[Fact]
	public async Task GetPagedAsync_PagesNeverOverlapAndCoverEverything()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		AddNumbered(context, world, "Entry", 14);
		EntryService service = CreateService(context);

		List<string> names = new();
		for (int page = 1; page <= 3; page++)
		{
			PagedResult<EntryListItemViewModel> result =
				await service.GetPagedAsync(new EntryQuery { PageSize = 6, Page = page });
			names.AddRange(result.Items.Select(e => e.Name));
		}

		Assert.Equal(14, names.Count);
		Assert.Equal(14, names.Distinct().Count());
	}
}