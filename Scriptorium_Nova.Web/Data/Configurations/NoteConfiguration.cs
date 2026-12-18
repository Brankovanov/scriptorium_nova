using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.HasQueryFilter(note => note.Entry.DeletedOn == null && note.Entry.World.DeletedOn == null);
        builder
            .HasOne(n => n.Entry)
            .WithMany(e => e.Notes)
            .HasForeignKey(n => n.EntryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(n => n.Author)
            .WithMany()
            .HasForeignKey(n => n.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}