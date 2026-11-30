namespace Scriptorium_Nova.Web.ViewModels.Worlds;

public class WorldDeleteViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public int EntryCount { get; set; }

    public int MemberCount { get; set; }
}