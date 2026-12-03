using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class EntryTypeConfiguration : IEntityTypeConfiguration<EntryType>
{
    public void Configure(EntityTypeBuilder<EntryType> builder)
    {
        builder.HasIndex(t => t.NameNormalized).IsUnique();

        builder.HasData(
            new EntryType { Id = 1, Name = "Faction", NameNormalized = "FACTION" },
            new EntryType { Id = 2, Name = "Location", NameNormalized = "LOCATION" },
            new EntryType { Id = 3, Name = "Character", NameNormalized = "CHARACTER" },
            new EntryType { Id = 4, Name = "Artifact", NameNormalized = "ARTIFACT" },
            new EntryType { Id = 5, Name = "Event", NameNormalized = "EVENT" });
    }
}