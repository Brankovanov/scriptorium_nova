namespace Scriptorium_Nova.Web.ViewModels.Admin;

public class AdminWorldDeleteViewModel
{
	public int Id { get; set; }

	public string Name { get; set; } = null!;

	public string OwnerName { get; set; } = null!;

	public int MembersCount { get; set; }

	public int EntriesCount { get; set; }
}