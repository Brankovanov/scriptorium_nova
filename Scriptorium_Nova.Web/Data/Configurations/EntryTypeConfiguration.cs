using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class EntryTypeConfiguration : IEntityTypeConfiguration<EntryType>
{
    public void Configure(EntityTypeBuilder<EntryType> builder)
    {
        builder.HasIndex(t => t.NameNormalized).IsUnique();

        List<EntryType> types = DefaultEntryTypes.Create();
        for (int index = 0; index < types.Count; index++)
        {
            // Preserve the IDs in the existing migration until types become world-owned.
            types[index].Id = index + 1;
        }

        builder.HasData(types);
    }
}