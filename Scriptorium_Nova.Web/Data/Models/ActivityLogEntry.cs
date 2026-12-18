using System.ComponentModel.DataAnnotations;

namespace Scriptorium_Nova.Web.Data.Models;

public sealed class ActivityLogEntry
{
    public long Id { get; set; }
    public int? WorldId { get; set; }
    [Required, MaxLength(450)]
    public string ActorId { get; set; } = null!;
    [MaxLength(450)]
    public string? SubjectUserId { get; set; }
    [Required, MaxLength(80)]
    public string Action { get; set; } = null!;
    [MaxLength(200)]
    public string? Detail { get; set; }
    public DateTime OccurredOn { get; set; } = DateTime.UtcNow;
}
