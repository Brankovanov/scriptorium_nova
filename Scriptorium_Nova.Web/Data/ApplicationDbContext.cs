using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Scriptorium_Nova.Web.Data.Models;

namespace Scriptorium_Nova.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<EntryType> EntryTypes { get; set; } = null!;
    public DbSet<Entry> Entries { get; set; } = null!;
    public DbSet<EntryRevision> EntryRevisions { get; set; } = null!;
    public DbSet<RelationshipType> RelationshipTypes { get; set; } = null!;
    public DbSet<Relationship> Relationships { get; set; } = null!;
    public DbSet<RelationshipTypeSourceEntryType> RelationshipTypeSourceEntryTypes { get; set; } = null!;
    public DbSet<RelationshipTypeTargetEntryType> RelationshipTypeTargetEntryTypes { get; set; } = null!;
    public DbSet<Tag> Tags { get; set; } = null!;
    public DbSet<EntryTag> EntryTags { get; set; } = null!;
    public DbSet<Note> Notes { get; set; } = null!;
    public DbSet<Comment> Comments { get; set; } = null!;
    public DbSet<EntryMedia> EntryMedia { get; set; } = null!;
    public DbSet<AttributeDefinition> AttributeDefinitions { get; set; } = null!;
    public DbSet<AttributeValue> AttributeValues { get; set; } = null!;
    public DbSet<World> Worlds { get; set; } = null!;
    public DbSet<WorldMember> WorldMembers { get; set; } = null!;
    public DbSet<WorldInvitation> WorldInvitations { get; set; } = null!;
    public DbSet<ActivityLogEntry> ActivityLogEntries { get; set; } = null!;
    public DbSet<Notification> Notifications { get; set; } = null!;
    public DbSet<UserSession> UserSessions { get; set; } = null!;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    private void ApplyAuditRules()
    {
        DateTime now = DateTime.UtcNow;

        foreach (EntityEntry<AuditableEntity> entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            entry.Property(e => e.CreatedOn).IsModified = false;
            entry.Property(e => e.ModifiedOn).CurrentValue = now;
        }

        foreach (EntityEntry<Entry> entry in ChangeTracker.Entries<Entry>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            entry.Property(e => e.RowVersion).CurrentValue = Guid.NewGuid();
            if (entry.State == EntityState.Modified)
            {
                entry.Property(e => e.RowVersion).IsModified = true;
            }
        }
    }
}