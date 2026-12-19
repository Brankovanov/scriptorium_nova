using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class EntryMedia : AuditableEntity
{
    [Key]
    public int Id { get; set; }

    [ForeignKey(nameof(Entry))]
    public int EntryId { get; set; }

    public virtual Entry Entry { get; set; } = null!;

    [ForeignKey(nameof(World))]
    public int WorldId { get; set; }

    public virtual World World { get; set; } = null!;

    [Required]
    [ForeignKey(nameof(UploadedBy))]
    public string UploadedById { get; set; } = null!;

    public virtual ApplicationUser UploadedBy { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.EntryMedia.OriginalFileNameMaxLength)]
    public string OriginalFileName { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.EntryMedia.StoredFileNameMaxLength)]
    public string StoredFileName { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.EntryMedia.StoredFileNameMaxLength)]
    public string ThumbnailFileName { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.EntryMedia.ContentTypeMaxLength)]
    public string ContentType { get; set; } = null!;

    public long SizeBytes { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int ThumbnailWidth { get; set; }

    public int ThumbnailHeight { get; set; }

    public bool IsCover { get; set; }
}
