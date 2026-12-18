using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public class WorldInvitationConfiguration : IEntityTypeConfiguration<WorldInvitation>
{
    public void Configure(EntityTypeBuilder<WorldInvitation> builder)
    {
        builder.HasQueryFilter(invitation => invitation.World.DeletedOn == null);
        builder.ToTable(table => table.HasCheckConstraint("CK_WorldInvitations_Role", "[Role] IN (1, 2)"));
        builder.HasIndex(invitation => new { invitation.WorldId, invitation.RecipientId }).IsUnique();
        builder.HasIndex(invitation => invitation.RecipientId);
        builder.HasOne(invitation => invitation.World).WithMany()
            .HasForeignKey(invitation => invitation.WorldId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(invitation => invitation.Recipient).WithMany()
            .HasForeignKey(invitation => invitation.RecipientId).OnDelete(DeleteBehavior.Restrict);
    }
}
