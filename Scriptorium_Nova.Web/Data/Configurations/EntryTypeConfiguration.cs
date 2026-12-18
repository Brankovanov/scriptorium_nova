using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class EntryTypeConfiguration : IEntityTypeConfiguration<EntryType>
{
    public void Configure(EntityTypeBuilder<EntryType> builder)
    {
        builder.HasQueryFilter(type => type.World.DeletedOn == null);
        builder.HasIndex(t => new { t.WorldId, t.NameNormalized }).IsUnique();
        builder.HasAlternateKey(t => new { t.Id, t.WorldId });

        builder.HasOne(t => t.World)
            .WithMany(w => w.EntryTypes)
            .HasForeignKey(t => t.WorldId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}