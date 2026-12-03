using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Implementations;

namespace ScriptoriumNova.Tests.Services;

public class CurrentUserServiceTests
{
	private static CurrentUserService Create(ClaimsPrincipal? user)
	{
		HttpContext? context = user == null ? null : new DefaultHttpContext { User = user };
		IHttpContextAccessor accessor = Substitute.For<IHttpContextAccessor>();
		accessor.HttpContext.Returns(context);

		return new CurrentUserService(accessor);
	}

	private static ClaimsPrincipal SignedIn(params string[] roles)
	{
		List<Claim> claims = new() { new Claim(ClaimTypes.NameIdentifier, "user-1") };
		claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

		return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
	}

	[Fact]
	public void NoHttpContext_MeansAnonymous()
	{
		CurrentUserService service = Create(null);

		Assert.Null(service.UserId);
		Assert.False(service.IsAuthenticated);
		Assert.False(service.IsInRole("Administrator"));
		Assert.Throws<ForbiddenException>(service.GetRequiredUserId);
	}

	[Fact]
	public void AnonymousPrincipal_IsNotAuthenticated()
	{
		CurrentUserService service = Create(new ClaimsPrincipal(new ClaimsIdentity()));

		Assert.False(service.IsAuthenticated);
		Assert.Throws<ForbiddenException>(service.GetRequiredUserId);
	}

	[Fact]
	public void SignedInUser_ExposesTheIdAndRoles()
	{
		CurrentUserService service = Create(SignedIn("Administrator"));

		Assert.Equal("user-1", service.UserId);
		Assert.Equal("user-1", service.GetRequiredUserId());
		Assert.True(service.IsAuthenticated);
		Assert.True(service.IsInRole("Administrator"));
		Assert.False(service.IsInRole("Other"));
	}
}