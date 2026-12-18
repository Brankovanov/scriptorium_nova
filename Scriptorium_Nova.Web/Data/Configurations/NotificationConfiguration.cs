using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.Property(item => item.RecipientId).HasMaxLength(450).IsRequired();
        builder.HasOne(item => item.Recipient).WithMany().HasForeignKey(item => item.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.RecipientId, item.Id });
    }
}
