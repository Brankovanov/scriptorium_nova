using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class WorldMemberConfiguration : IEntityTypeConfiguration<WorldMember>
{
    public void Configure(EntityTypeBuilder<WorldMember> builder)
    {
        builder.HasQueryFilter(member => member.World.DeletedOn == null);
        builder.HasKey(m => new { m.WorldId, m.UserId });

        builder
            .HasOne(m => m.World)
            .WithMany(w => w.Members)
            .HasForeignKey(m => m.WorldId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // "My worlds" filters by user, which the composite key (WorldId first) does not cover.
        builder.HasIndex(m => m.UserId);
    }
}