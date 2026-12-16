using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class Tag
{
    private string name = null!;

    public Tag()
    {
        EntryTags = new HashSet<EntryTag>();
    }

    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(EntityValidation.Tag.NameMaxLength, MinimumLength = 1)]
    public string Name
    {
        get => name;
        set
        {
            name = value;
            NameNormalized = UniqueNameNormalizer.Normalize(value);
        }
    }

    [Required]
    [StringLength(EntityValidation.Tag.NameMaxLength)]
    public string NameNormalized { get; set; } = null!;

    public int WorldId { get; set; }

    public virtual World World { get; set; } = null!;

    public virtual ICollection<EntryTag> EntryTags { get; set; }
}
