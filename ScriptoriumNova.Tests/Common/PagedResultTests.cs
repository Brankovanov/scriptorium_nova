using Scriptorium_Nova.Web.Common;

namespace ScriptoriumNova.Tests.Common;

public class PagedResultTests
{
	[Theory]
	[InlineData(0, 6, 0)]
	[InlineData(1, 6, 1)]
	[InlineData(6, 6, 1)]
	[InlineData(7, 6, 2)]
	[InlineData(13, 6, 3)]
	public void TotalPages_RoundsUp(int totalCount, int pageSize, int expected)
	{
		PagedResult<int> result = new() { TotalCount = totalCount, PageSize = pageSize };

		Assert.Equal(expected, result.TotalPages);
	}

	[Theory]
	[InlineData(1, 6, 8, 1, 6)]
	[InlineData(2, 6, 8, 7, 8)]
	[InlineData(1, 6, 0, 0, 0)]
	public void ItemNumbers_DescribeTheVisibleRange(int page, int pageSize, int total, int first, int last)
	{
		PagedResult<int> result = new() { Page = page, PageSize = pageSize, TotalCount = total };

		Assert.Equal(first, result.FirstItemNumber);
		Assert.Equal(last, result.LastItemNumber);
	}

	[Fact]
	public void HasPreviousAndHasNext_FollowThePage()
	{
		PagedResult<int> middle = new() { Page = 2, PageSize = 6, TotalCount = 20 };
		PagedResult<int> first = new() { Page = 1, PageSize = 6, TotalCount = 20 };
		PagedResult<int> last = new() { Page = 4, PageSize = 6, TotalCount = 20 };

		Assert.True(middle.HasPrevious);
		Assert.True(middle.HasNext);
		Assert.False(first.HasPrevious);
		Assert.False(last.HasNext);
	}
}