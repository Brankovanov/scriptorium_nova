using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.HasQueryFilter(comment => comment.Entry.DeletedOn == null && comment.Entry.World.DeletedOn == null);
        builder.HasOne(comment => comment.Entry)
            .WithMany(entry => entry.Comments)
            .HasForeignKey(comment => comment.EntryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(comment => comment.Author)
            .WithMany()
            .HasForeignKey(comment => comment.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(comment => new { comment.EntryId, comment.CreatedOn, comment.Id });
    }
}
