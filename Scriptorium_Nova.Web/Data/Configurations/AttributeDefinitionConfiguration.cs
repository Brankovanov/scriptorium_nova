using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public sealed class AttributeDefinitionConfiguration : IEntityTypeConfiguration<AttributeDefinition>
{
    public void Configure(EntityTypeBuilder<AttributeDefinition> builder)
    {
        builder.Property(definition => definition.NameNormalized).IsRequired();
        builder.Property(definition => definition.DataType).HasConversion<int>();
        builder.HasQueryFilter(definition => definition.EntryType.World.DeletedOn == null);

        builder.HasOne(definition => definition.EntryType)
            .WithMany(type => type.AttributeDefinitions)
            .HasForeignKey(definition => definition.EntryTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(definition => new { definition.EntryTypeId, definition.NameNormalized }).IsUnique();
        builder.HasIndex(definition => new { definition.EntryTypeId, definition.Order });
    }
}
