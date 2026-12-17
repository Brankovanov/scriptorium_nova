namespace Scriptorium_Nova.Web.ViewModels.Tags;

public class WorldTagIndexViewModel
{
    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public IReadOnlyList<WorldTagListItemViewModel> Tags { get; set; } = [];
}
