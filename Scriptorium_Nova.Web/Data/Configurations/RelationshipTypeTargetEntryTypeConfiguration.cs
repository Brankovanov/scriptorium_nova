using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class RelationshipTypeTargetEntryTypeConfiguration : IEntityTypeConfiguration<RelationshipTypeTargetEntryType>
{
    public void Configure(EntityTypeBuilder<RelationshipTypeTargetEntryType> builder)
    {
        builder.HasQueryFilter(item => item.RelationshipType.World.DeletedOn == null);
        builder.HasKey(allowedType => new { allowedType.RelationshipTypeId, allowedType.EntryTypeId });

        builder.HasOne(allowedType => allowedType.RelationshipType)
            .WithMany(type => type.TargetEntryTypes)
            .HasForeignKey(allowedType => new { allowedType.RelationshipTypeId, allowedType.WorldId })
            .HasPrincipalKey(type => new { type.Id, type.WorldId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(allowedType => allowedType.EntryType)
            .WithMany()
            .HasForeignKey(allowedType => new { allowedType.EntryTypeId, allowedType.WorldId })
            .HasPrincipalKey(type => new { type.Id, type.WorldId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
