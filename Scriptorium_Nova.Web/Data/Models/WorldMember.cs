using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class WorldMember
{
    public int WorldId { get; set; }

    public virtual World World { get; set; } = null!;

    [Required]
    public string UserId { get; set; } = null!;

    public virtual ApplicationUser User { get; set; } = null!;

    public WorldRole Role { get; set; }

    public DateTime AddedOn { get; set; } = DateTime.UtcNow;
}