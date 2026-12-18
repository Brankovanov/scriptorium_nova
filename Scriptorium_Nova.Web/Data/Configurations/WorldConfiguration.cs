using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class WorldConfiguration : IEntityTypeConfiguration<World>
{
    public void Configure(EntityTypeBuilder<World> builder)
    {
        builder.HasQueryFilter(world => world.DeletedOn == null);
        builder.Property(world => world.DeletedOn).IsConcurrencyToken();
        builder.Property(world => world.Visibility).HasDefaultValue(WorldVisibility.Private);
        builder.Property(world => world.Slug).HasMaxLength(EntityValidation.World.SlugMaxLength).IsRequired();
        builder.Property(world => world.ShareToken).HasMaxLength(EntityValidation.World.ShareTokenMaxLength);
        builder.Property(world => world.AllowedOrigins).HasMaxLength(EntityValidation.World.AllowedOriginsMaxLength);
        builder.HasIndex(world => world.Slug).IsUnique();

        builder
            .HasOne(w => w.Owner)
            .WithMany()
            .HasForeignKey(w => w.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}