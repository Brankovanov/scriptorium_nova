using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public class WorldListItemViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public WorldRole Role { get; set; }

    public int EntryCount { get; set; }

    public int MemberCount { get; set; }
}