using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class AttributeDefinition
{
    public AttributeDefinition()
    {
        Values = new HashSet<AttributeValue>();
    }

    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(EntityValidation.EntryType.NameMaxLength, MinimumLength = 2)]
    public string Name
    {
        get => name;
        set
        {
            name = value;
            NameNormalized = UniqueNameNormalizer.Normalize(value);
        }
    }

    private string name = null!;

    [Required]
    [StringLength(EntityValidation.EntryType.NameMaxLength)]
    public string NameNormalized { get; set; } = null!;

    public AttributeDataType DataType { get; set; }

    public bool Required { get; set; }

    public int Order { get; set; }

    [StringLength(4000)]
    public string? ChoicesJson { get; set; }

    public int EntryTypeId { get; set; }

    public virtual EntryType EntryType { get; set; } = null!;

    public virtual ICollection<AttributeValue> Values { get; set; }
}
