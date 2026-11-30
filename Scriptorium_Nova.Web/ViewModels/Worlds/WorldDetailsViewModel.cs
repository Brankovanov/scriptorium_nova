using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public class WorldDetailsViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string OwnerName { get; set; } = null!;

    public DateTime CreatedOn { get; set; }

    public WorldRole Role { get; set; }

    public bool CanManage { get; set; }

    public int EntryCount { get; set; }

    public int MemberCount { get; set; }
}