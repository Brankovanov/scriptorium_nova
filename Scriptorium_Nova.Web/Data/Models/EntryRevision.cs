using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class EntryRevision
{
    public int Id { get; set; }

    public int EntryId { get; set; }

    public virtual Entry Entry { get; set; } = null!;

    public int WorldId { get; set; }

    [Required]
    [StringLength(EntityValidation.Entry.NameMaxLength)]
    public string Name { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.Entry.SummaryMaxLength)]
    public string Summary { get; set; } = null!;

    [StringLength(EntityValidation.Entry.DetailsMaxLength)]
    public string? Details { get; set; }

    public EntryStatus Status { get; set; }

    public string? AuthorId { get; set; }

    public virtual ApplicationUser? Author { get; set; }

    public DateTime RecordedOn { get; set; }

    [StringLength(EntityValidation.EntryRevision.ChangeNoteMaxLength)]
    public string? ChangeNote { get; set; }

    public bool IsBaseline { get; set; }
}
