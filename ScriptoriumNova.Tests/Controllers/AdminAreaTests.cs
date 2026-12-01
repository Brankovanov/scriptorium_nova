using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Areas.Admin.Controllers;
using Scriptorium_Nova.Web.Common;

namespace ScriptoriumNova.Tests.Controllers;

public class AdminAreaTests
{
	[Fact]
	public void AdminController_RequiresAdministratorRoleInAdminArea()
	{
		AuthorizeAttribute? authorize = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>();
		AreaAttribute? area = typeof(AdminController).GetCustomAttribute<AreaAttribute>();

		Assert.NotNull(authorize);
		Assert.Equal(RoleNames.Administrator, authorize.Roles);
		Assert.NotNull(area);
		Assert.Equal("Admin", area.RouteValue);
	}

	[Fact]
	public void EveryControllerInTheAdminNamespace_DerivesFromAdminController()
	{
		List<Type> controllers = typeof(AdminController).Assembly.GetTypes()
			.Where(t => t.Namespace == typeof(AdminController).Namespace
						&& t.IsClass
						&& !t.IsAbstract
						&& t.Name.EndsWith("Controller"))
			.ToList();

		Assert.NotEmpty(controllers);
		Assert.All(controllers, controller =>
			Assert.True(
				typeof(AdminController).IsAssignableFrom(controller),
				$"{controller.Name} must derive from AdminController."));
	}
}