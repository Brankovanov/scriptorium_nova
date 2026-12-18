using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class EntryConfiguration : IEntityTypeConfiguration<Entry>
{
    public void Configure(EntityTypeBuilder<Entry> builder)
    {
        builder.Property(e => e.RowVersion).IsConcurrencyToken();
        builder.Property(e => e.Status).HasDefaultValue(EntryStatus.Draft);
        builder.Property(e => e.IsPublished).HasDefaultValue(false);
        builder.HasQueryFilter(e => e.DeletedOn == null && e.World.DeletedOn == null);

        builder
            .HasOne(e => e.EntryType)
            .WithMany(t => t.Entries)
            .HasForeignKey(e => new { e.EntryTypeId, e.WorldId })
            .HasPrincipalKey(t => new { t.Id, t.WorldId })
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.World)
            .WithMany(w => w.Entries)
            .HasForeignKey(e => e.WorldId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.CreatedBy)
            .WithMany()
            .HasForeignKey(e => e.CreatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasIndex(e => new { e.WorldId, e.EntryTypeId, e.NameNormalized })
            .IsUnique();
    }
}