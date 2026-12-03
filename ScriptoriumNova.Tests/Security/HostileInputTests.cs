using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.ViewModels.Entries;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Security;

public sealed class HostileInputTests : IDisposable
{
	private const string UserId = "hostile-user";

	private readonly TestDbFactory factory = new();

	public void Dispose() => factory.Dispose();

	[Theory]
	[InlineData("<script>alert('x')</script>")]
	[InlineData("<br />")]
	[InlineData("<img src=x onerror=alert(1)>")]
	[InlineData("javascript:alert(1)")]
	[InlineData("\"><svg onload=alert(1)>")]
	public async Task CreateAsync_StoresHostileTextExactlyAsTyped(string payload)
	{
		await using ApplicationDbContext context = factory.CreateContext();
		World world = TestData.AddUserWithWorld(context, UserId);
		EntryService service = new(context, TestData.CurrentUser(UserId), new WorldAccessService(context, TestData.CurrentUser(UserId)));

		int id = await service.CreateAsync(new EntryFormViewModel
		{
			WorldId = world.Id,
			Name = $"Evil {payload}",
			Summary = $"Summary {payload}",
			Details = $"Details {payload}",
			EntryTypeId = 1
		});

		EntryDetailsViewModel? details = await service.GetDetailsAsync(id);

		Assert.NotNull(details);
		Assert.Equal($"Evil {payload}", details.Name);
		Assert.Equal($"Summary {payload}", details.Summary);
		Assert.Equal($"Details {payload}", details.Details);
	}
}