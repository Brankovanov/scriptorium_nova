using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class EntryType
{
    private string name = null!;

    public EntryType()
    {
        Entries = new HashSet<Entry>();
        AttributeDefinitions = new HashSet<AttributeDefinition>();
    }

    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(
        EntityValidation.EntryType.NameMaxLength,
        MinimumLength = EntityValidation.EntryType.NameMinLength,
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
    [StringLength(EntityValidation.EntryType.NameMaxLength)]
    public string NameNormalized { get; set; } = null!;

    [StringLength(
        EntityValidation.EntryType.DescriptionMaxLength,
        ErrorMessage = "Description cannot exceed {1} characters.")]
    public string? Description { get; set; }

    public int WorldId { get; set; }

    public virtual World World { get; set; } = null!;

    public virtual ICollection<Entry> Entries { get; set; }

    public virtual ICollection<AttributeDefinition> AttributeDefinitions { get; set; }
}