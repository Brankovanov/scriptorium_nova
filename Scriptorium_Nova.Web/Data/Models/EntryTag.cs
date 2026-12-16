namespace Scriptorium_Nova.Web.Data.Models;

public class EntryTag
{
    public int EntryId { get; set; }

    public virtual Entry Entry { get; set; } = null!;

    public int TagId { get; set; }

    public virtual Tag Tag { get; set; } = null!;

    public int WorldId { get; set; }
}
