namespace Scriptorium_Nova.Web.ViewModels.Entries;

public sealed record TrashedEntryViewModel(int Id, string Name, string TypeName, DateTime DeletedOn);
