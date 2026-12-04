using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Admin;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class AdminDashboardServiceTests : IDisposable
{
	private readonly TestDbFactory factory = new();

	public void Dispose() => factory.Dispose();

	[Fact]
	public async Task GetSummaryAsync_CountsEverythingAcrossAllWorlds()
	{
		using (ApplicationDbContext setup = factory.CreateContext())
		{
			World a = TestData.AddUserWithWorld(setup, "a");
			World b = TestData.AddUserWithWorld(setup, "b");
			TestData.AddEntry(setup, a.Id, "a");
			TestData.AddEntry(setup, b.Id, "b");
		}

		await using ApplicationDbContext context = factory.CreateContext();
		AdminDashboardService service = new(context, TestData.CurrentUser("a", isAdministrator: true));

		AdminDashboardViewModel summary = await service.GetSummaryAsync();

		Assert.Equal(2, summary.UsersCount);
		Assert.Equal(2, summary.WorldsCount);
		Assert.Equal(2, summary.EntriesCount);
		Assert.Equal(10, summary.EntryTypesCount);
	}

	[Fact]
	public async Task GetSummaryAsync_NonAdministrator_ThrowsForbidden()
	{
		await using ApplicationDbContext context = factory.CreateContext();
		AdminDashboardService service = new(context, TestData.CurrentUser("a"));

		await Assert.ThrowsAsync<ForbiddenException>(service.GetSummaryAsync);
	}
}