namespace Scriptorium_Nova.Web.ViewModels.Admin;

public class AdminEntryTypeListItemViewModel
{
	public int Id { get; set; }

	public string Name { get; set; } = null!;

	public string? Description { get; set; }

	public string WorldName { get; set; } = null!;

	public int EntriesCount { get; set; }
}