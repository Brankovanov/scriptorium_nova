using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public abstract class AdminServiceBase
{
	private readonly ICurrentUserService currentUser;

	protected AdminServiceBase(ICurrentUserService currentUser)
	{
		this.currentUser = currentUser;
	}

	protected string CurrentUserId => currentUser.GetRequiredUserId();

	protected void EnsureAdministrator()
	{
		if (!currentUser.IsInRole(RoleNames.Administrator))
		{
			throw new ForbiddenException("This action requires the Administrator role.");
		}
	}
}