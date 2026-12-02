using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Scriptorium_Nova.Web.Controllers;

namespace ScriptoriumNova.Tests.Controllers;

public class ControllerAuthorizationTests
{
	[Theory]
	[InlineData(typeof(EntriesController))]
	[InlineData(typeof(NotesController))]
	[InlineData(typeof(EntryTypesController))]
	[InlineData(typeof(WorldsController))]
	public void PrivateController_RequiresAuthorization(Type controllerType)
	{
		Assert.NotNull(controllerType.GetCustomAttribute<AuthorizeAttribute>());
	}

	[Fact]
	public void HomeController_IsPublic()
	{
		Assert.Null(typeof(HomeController).GetCustomAttribute<AuthorizeAttribute>());
	}
}