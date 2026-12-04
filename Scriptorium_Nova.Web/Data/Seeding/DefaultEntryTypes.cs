using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Seeding;

public static class DefaultEntryTypes
{
    public const string Faction = "Faction";
    public const string Location = "Location";
    public const string Character = "Character";
    public const string Artifact = "Artifact";
    public const string Event = "Event";

    public static List<EntryType> Create() => new()
    {
        new EntryType { Name = Faction },
        new EntryType { Name = Location },
        new EntryType { Name = Character },
        new EntryType { Name = Artifact },
        new EntryType { Name = Event }
    };
}
