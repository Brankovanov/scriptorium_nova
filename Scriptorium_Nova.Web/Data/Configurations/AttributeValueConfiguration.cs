using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public sealed class AttributeValueConfiguration : IEntityTypeConfiguration<AttributeValue>
{
    public void Configure(EntityTypeBuilder<AttributeValue> builder)
    {
        builder.Property(value => value.Value).IsRequired().HasMaxLength(2000);
        builder.HasQueryFilter(value => value.Entry.DeletedOn == null && value.Entry.World.DeletedOn == null);

        builder.HasOne(value => value.Entry)
            .WithMany(entry => entry.AttributeValues)
            .HasForeignKey(value => value.EntryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(value => value.Definition)
            .WithMany(definition => definition.Values)
            .HasForeignKey(value => value.DefinitionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(value => new { value.EntryId, value.DefinitionId }).IsUnique();
    }
}
