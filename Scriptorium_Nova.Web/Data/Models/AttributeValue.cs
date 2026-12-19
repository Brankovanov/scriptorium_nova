using System.ComponentModel.DataAnnotations;

namespace Scriptorium_Nova.Web.Data.Models;

public class AttributeValue
{
    [Key]
    public int Id { get; set; }

    public int EntryId { get; set; }

    public virtual Entry Entry { get; set; } = null!;

    public int DefinitionId { get; set; }

    public virtual AttributeDefinition Definition { get; set; } = null!;

    [Required]
    [StringLength(2000)]
    public string Value { get; set; } = string.Empty;
}
