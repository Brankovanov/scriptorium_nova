using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Seeding;

public static class DefaultRelationshipTypes
{
    public static List<RelationshipType> Create() =>
    [
        new RelationshipType { Name = "based in", InverseName = "base of" },
        new RelationshipType { Name = "member of", InverseName = "has member" }
    ];
}
