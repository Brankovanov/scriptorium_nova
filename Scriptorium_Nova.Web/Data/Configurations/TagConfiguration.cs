using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.HasQueryFilter(tag => tag.World.DeletedOn == null);
        builder.HasIndex(tag => new { tag.WorldId, tag.NameNormalized }).IsUnique();
        builder.HasAlternateKey(tag => new { tag.Id, tag.WorldId });

        builder.HasOne(tag => tag.World)
            .WithMany(world => world.Tags)
            .HasForeignKey(tag => tag.WorldId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
