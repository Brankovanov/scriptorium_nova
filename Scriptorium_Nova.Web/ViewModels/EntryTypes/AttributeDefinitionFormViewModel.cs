using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public sealed class AttributeDefinitionFormViewModel
{
    public int WorldId { get; set; }

    public int EntryTypeId { get; set; }

    public string WorldName { get; set; } = null!;

    public string EntryTypeName { get; set; } = null!;

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = null!;

    [EnumDataType(typeof(AttributeDataType))]
    public AttributeDataType DataType { get; set; }

    public bool Required { get; set; }

    [Range(0, 1000)]
    public int Order { get; set; }

    [StringLength(4000)]
    [Display(Name = "Choices (comma separated)")]
    public string? Choices { get; set; }
}
