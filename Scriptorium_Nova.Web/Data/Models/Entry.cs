using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class Entry : AuditableEntity
{
    private string name = null!;

    public Entry()
    {
        Notes = new HashSet<Note>();
        Comments = new HashSet<Comment>();
        OutgoingRelationships = new HashSet<Relationship>();
        IncomingRelationships = new HashSet<Relationship>();
        EntryTags = new HashSet<EntryTag>();
        Media = new HashSet<EntryMedia>();
        AttributeValues = new HashSet<AttributeValue>();
    }

    [Key]
    public int Id { get; set; }

    public Guid RowVersion { get; set; }

    public DateTime? DeletedOn { get; set; }

    [Required]
    [StringLength(
        EntityValidation.Entry.NameMaxLength,
        MinimumLength = EntityValidation.Entry.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    public string Name
    {
        get => this.name;
        set
        {
            this.name = value;
            this.NameNormalized = UniqueNameNormalizer.Normalize(value);
        }
    }

    [Required]
    [StringLength(EntityValidation.Entry.NameMaxLength)]
    public string NameNormalized { get; set; } = null!;

    [Required]
    [StringLength(
        EntityValidation.Entry.SummaryMaxLength,
        MinimumLength = EntityValidation.Entry.SummaryMinLength,
        ErrorMessage = "Summary must be between {2} and {1} characters.")]
    public string Summary { get; set; } = null!;

    [StringLength(
        EntityValidation.Entry.DetailsMaxLength,
        ErrorMessage = "Details cannot exceed {1} characters.")]
    public string? Details { get; set; }

    public EntryStatus Status { get; set; } = EntryStatus.Draft;

    public bool IsPublished { get; set; }

    public int? TimelineEra { get; set; }

    public int? TimelineYear { get; set; }

    public int? TimelineMonth { get; set; }

    public int? TimelineDay { get; set; }

    [ForeignKey(nameof(EntryType))]
    public int EntryTypeId { get; set; }

    public virtual EntryType EntryType { get; set; } = null!;

    [ForeignKey(nameof(World))]
    public int WorldId { get; set; }

    public virtual World World { get; set; } = null!;

    [Required]
    [ForeignKey(nameof(CreatedBy))]
    public string CreatedById { get; set; } = null!;

    public virtual ApplicationUser CreatedBy { get; set; } = null!;

    public virtual ICollection<Note> Notes { get; set; }

    public virtual ICollection<Comment> Comments { get; set; }

    public virtual ICollection<Relationship> OutgoingRelationships { get; set; }

    public virtual ICollection<Relationship> IncomingRelationships { get; set; }

    public virtual ICollection<EntryTag> EntryTags { get; set; }

    public virtual ICollection<EntryMedia> Media { get; set; }

    public virtual ICollection<AttributeValue> AttributeValues { get; set; }
}
