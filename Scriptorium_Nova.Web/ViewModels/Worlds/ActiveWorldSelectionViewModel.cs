namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public class ActiveWorldSelectionViewModel
{
    public IReadOnlyList<WorldListItemViewModel> Worlds { get; set; } = [];

    public int? ActiveWorldId { get; set; }
}
