namespace Scriptorium_Nova.Web.ViewModels.Admin;

public class AdminUserListItemViewModel
{
	public string Id { get; set; } = null!;

	public string DisplayName { get; set; } = null!;

	public string? Email { get; set; }

	public bool IsAdministrator { get; set; }

	public bool IsLocked { get; set; }

	public int WorldsCount { get; set; }

	public bool IsCurrentUser { get; set; }
}