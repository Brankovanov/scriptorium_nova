using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public sealed class EntryAttributeInputViewModel
{
    public int DefinitionId { get; set; }

    public string Name { get; set; } = null!;

    public AttributeDataType DataType { get; set; }

    public bool Required { get; set; }

    public string? Value { get; set; }

    public IReadOnlyList<string> Choices { get; set; } = [];
}
