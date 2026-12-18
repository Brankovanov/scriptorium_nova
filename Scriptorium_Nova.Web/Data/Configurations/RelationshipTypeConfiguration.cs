using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class RelationshipTypeConfiguration : IEntityTypeConfiguration<RelationshipType>
{
    public void Configure(EntityTypeBuilder<RelationshipType> builder)
    {
        builder.HasQueryFilter(type => type.World.DeletedOn == null);
        builder.HasIndex(type => new { type.WorldId, type.NameNormalized }).IsUnique();
        builder.HasAlternateKey(type => new { type.Id, type.WorldId });

        builder.HasOne(type => type.World)
            .WithMany(world => world.RelationshipTypes)
            .HasForeignKey(type => type.WorldId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
