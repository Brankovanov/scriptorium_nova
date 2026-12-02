namespace Scriptorium_Nova.Web.ViewModels.Admin;

public class AdminWorldListItemViewModel
{
	public int Id { get; set; }

	public string Name { get; set; } = null!;

	public string OwnerName { get; set; } = null!;

	public string? OwnerEmail { get; set; }

	public int MembersCount { get; set; }

	public int EntriesCount { get; set; }

	public DateTime CreatedOn { get; set; }
}