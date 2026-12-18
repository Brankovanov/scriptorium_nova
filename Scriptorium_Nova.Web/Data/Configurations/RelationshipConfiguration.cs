using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class RelationshipConfiguration : IEntityTypeConfiguration<Relationship>
{
    public void Configure(EntityTypeBuilder<Relationship> builder)
    {
        builder.HasQueryFilter(relationship => relationship.SourceEntry.DeletedOn == null && relationship.TargetEntry.DeletedOn == null && relationship.SourceEntry.World.DeletedOn == null);
        builder.HasIndex(relationship => new
        {
            relationship.SourceEntryId,
            relationship.TargetEntryId,
            relationship.RelationshipTypeId
        }).IsUnique();

        builder.HasIndex(relationship => relationship.TargetEntryId);

        builder.HasOne(relationship => relationship.SourceEntry)
            .WithMany(entry => entry.OutgoingRelationships)
            .HasForeignKey(relationship => relationship.SourceEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(relationship => relationship.TargetEntry)
            .WithMany(entry => entry.IncomingRelationships)
            .HasForeignKey(relationship => relationship.TargetEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(relationship => relationship.RelationshipType)
            .WithMany(type => type.Relationships)
            .HasForeignKey(relationship => new { relationship.RelationshipTypeId, relationship.WorldId })
            .HasPrincipalKey(type => new { type.Id, type.WorldId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
