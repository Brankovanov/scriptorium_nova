using System;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;

namespace Scriptorium_Nova.Web.ViewModels.EntryTypes;

public class EntryTypeSelectViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int WorldId { get; set; }
    public string WorldName { get; set; } = null!;
    public string DisplayName => $"{WorldName}: {Name}";
}
