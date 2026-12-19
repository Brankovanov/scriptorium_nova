using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public sealed class EntryMediaConfiguration : IEntityTypeConfiguration<EntryMedia>
{
    public void Configure(EntityTypeBuilder<EntryMedia> builder)
    {
        builder.Property(media => media.OriginalFileName)
            .HasMaxLength(EntityValidation.EntryMedia.OriginalFileNameMaxLength)
            .IsRequired();
        builder.Property(media => media.StoredFileName)
            .HasMaxLength(EntityValidation.EntryMedia.StoredFileNameMaxLength)
            .IsRequired();
        builder.Property(media => media.ThumbnailFileName)
            .HasMaxLength(EntityValidation.EntryMedia.StoredFileNameMaxLength)
            .IsRequired();
        builder.Property(media => media.ContentType)
            .HasMaxLength(EntityValidation.EntryMedia.ContentTypeMaxLength)
            .IsRequired();

        builder.HasQueryFilter(media => media.Entry.DeletedOn == null && media.World.DeletedOn == null);

        builder.HasOne(media => media.Entry)
            .WithMany(entry => entry.Media)
            .HasForeignKey(media => media.EntryId)
            .HasPrincipalKey(entry => entry.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(media => media.World)
            .WithMany()
            .HasForeignKey(media => media.WorldId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(media => media.UploadedBy)
            .WithMany()
            .HasForeignKey(media => media.UploadedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(media => new { media.WorldId, media.EntryId });
        builder.HasIndex(media => media.EntryId)
            .IsUnique()
            .HasFilter("[IsCover] = 1");
    }
}
