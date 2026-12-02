using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;

namespace ScriptoriumNova.Tests.Infrastructure;

public sealed class TestIdentityHost : IDisposable
{
	private readonly SqliteConnection connection;
	private readonly ServiceProvider provider;

	public TestIdentityHost()
	{
		connection = new SqliteConnection("DataSource=:memory:");
		connection.Open();

		ServiceCollection services = new();
		services.AddLogging();
		services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
		services
			.AddIdentityCore<ApplicationUser>()
			.AddRoles<IdentityRole>()
			.AddEntityFrameworkStores<ApplicationDbContext>();

		provider = services.BuildServiceProvider();

		using IServiceScope scope = provider.CreateScope();
		scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
	}

	public IServiceScope CreateScope() => provider.CreateScope();

	public static async Task<ApplicationUser> AddUserAsync(
		IServiceProvider services,
		string id,
		params string[] roleNames)
	{
		UserManager<ApplicationUser> users = services.GetRequiredService<UserManager<ApplicationUser>>();
		RoleManager<IdentityRole> roles = services.GetRequiredService<RoleManager<IdentityRole>>();

		foreach (string roleName in roleNames)
		{
			if (!await roles.RoleExistsAsync(roleName))
			{
				await roles.CreateAsync(new IdentityRole(roleName));
			}
		}

		ApplicationUser user = new()
		{
			Id = id,
			UserName = $"{id}@test.local",
			Email = $"{id}@test.local",
			DisplayName = $"User {id}"
		};

		IdentityResult created = await users.CreateAsync(user);
		if (!created.Succeeded)
		{
			throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
		}

		foreach (string roleName in roleNames)
		{
			await users.AddToRoleAsync(user, roleName);
		}

		return user;
	}

	public void Dispose()
	{
		provider.Dispose();
		connection.Dispose();
	}
}