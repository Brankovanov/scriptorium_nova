using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class EntryRevisionConfiguration : IEntityTypeConfiguration<EntryRevision>
{
    public void Configure(EntityTypeBuilder<EntryRevision> builder)
    {
        builder.HasQueryFilter(revision => revision.Entry.DeletedOn == null && revision.Entry.World.DeletedOn == null);
        builder.HasOne(revision => revision.Entry)
            .WithMany()
            .HasForeignKey(revision => revision.EntryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(revision => revision.Author)
            .WithMany()
            .HasForeignKey(revision => revision.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(revision => new { revision.EntryId, revision.RecordedOn, revision.Id });
    }
}
