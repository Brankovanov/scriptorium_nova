using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class EntryTagConfiguration : IEntityTypeConfiguration<EntryTag>
{
    public void Configure(EntityTypeBuilder<EntryTag> builder)
    {
        builder.HasQueryFilter(entryTag => entryTag.Entry.DeletedOn == null && entryTag.Entry.World.DeletedOn == null);
        builder.HasKey(entryTag => new { entryTag.EntryId, entryTag.TagId });
        builder.HasIndex(entryTag => new { entryTag.TagId, entryTag.WorldId });

        builder.HasOne(entryTag => entryTag.Entry)
            .WithMany(entry => entry.EntryTags)
            .HasForeignKey(entryTag => entryTag.EntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entryTag => entryTag.Tag)
            .WithMany(tag => tag.EntryTags)
            .HasForeignKey(entryTag => new { entryTag.TagId, entryTag.WorldId })
            .HasPrincipalKey(tag => new { tag.Id, tag.WorldId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
