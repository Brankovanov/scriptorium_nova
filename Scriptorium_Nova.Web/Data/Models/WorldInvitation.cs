using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class WorldInvitation
{
    public int Id { get; set; }
    public int WorldId { get; set; }
    public World World { get; set; } = null!;
    public string RecipientId { get; set; } = null!;
    public ApplicationUser Recipient { get; set; } = null!;
    public WorldRole Role { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}
