using System.Data;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Attributes;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class WorldService : IWorldService
{
    private readonly ApplicationDbContext context;
    private readonly ICurrentUserService currentUser;
    private readonly IWorldAccessService worldAccess;

    public WorldService(
        ApplicationDbContext context,
        ICurrentUserService currentUser,
        IWorldAccessService worldAccess)
    {
        this.context = context;
        this.currentUser = currentUser;
        this.worldAccess = worldAccess;
    }

    public async Task<IEnumerable<WorldListItemViewModel>> GetMineAsync()
    {
        string userId = currentUser.GetRequiredUserId();

        return await context.WorldMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderBy(m => m.World.Name)
            .Select(m => new WorldListItemViewModel
            {
                Id = m.WorldId,
                Name = m.World.Name,
                Description = m.World.Description,
                Role = m.Role,
                EntryCount = m.World.Entries.Count,
                MemberCount = m.World.Members.Count
            })
            .ToListAsync();
    }

    public async Task<int> CreateAsync(WorldFormViewModel model)
    {
        string userId = currentUser.GetRequiredUserId();
        string name = model.Name.Trim();
        HashSet<string> existingSlugs = new(
            await context.Worlds.IgnoreQueryFilters().Select(world => world.Slug).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        World world = new World
        {
            Name = name,
            Slug = WorldSlug.CreateUnique(name, existingSlugs),
            Description = NormalizeOptional(model.Description),
            OwnerId = userId,
            EntryTypes = DefaultEntryTypes.Create(),
            RelationshipTypes = DefaultRelationshipTypes.Create()
        };

        // Added through the navigation, so the world and its Owner membership
        // are saved in the same transaction.
        world.Members.Add(new WorldMember { UserId = userId, Role = WorldRole.Owner });

        await context.Worlds.AddAsync(world);
        await context.SaveChangesAsync();

        return world.Id;
    }

    public async Task<WorldDetailsViewModel> GetDetailsAsync(int worldId)
    {
        WorldRole role = await worldAccess.RequireRoleAsync(worldId, WorldRole.Reader);

        WorldDetailsViewModel model = await context.Worlds
            .AsNoTracking()
            .Where(w => w.Id == worldId)
            .Select(w => new WorldDetailsViewModel
            {
                Id = w.Id,
                Name = w.Name,
                Description = w.Description,
                OwnerName = w.Owner.DisplayName,
                CreatedOn = w.CreatedOn,
                EntryCount = w.Entries.Count,
                MemberCount = w.Members.Count
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException(NotFoundMessage(worldId));

        model.EntryTypeCounts = await context.EntryTypes
            .AsNoTracking()
            .Where(type => type.WorldId == worldId)
            .OrderBy(type => type.Name)
            .Select(type => new WorldEntryTypeCountViewModel
            {
                Name = type.Name,
                EntryCount = type.Entries.Count(entry => entry.WorldId == worldId)
            })
            .ToListAsync();

        model.RecentEdits = await context.Entries
            .AsNoTracking()
            .Where(entry => entry.WorldId == worldId)
            .OrderByDescending(entry => entry.ModifiedOn ?? entry.CreatedOn)
            .ThenByDescending(entry => entry.Id)
            .Take(5)
            .Select(entry => new WorldRecentEntryViewModel
            {
                Id = entry.Id,
                Name = entry.Name,
                LastModifiedOn = entry.ModifiedOn ?? entry.CreatedOn
            })
            .ToListAsync();

        model.TagCloud = await context.Tags
            .AsNoTracking()
            .Where(tag => tag.WorldId == worldId && tag.EntryTags.Any())
            .OrderBy(tag => tag.Name)
            .Select(tag => new WorldTagCloudItemViewModel
            {
                Name = tag.Name,
                EntryCount = tag.EntryTags.Count
            })
            .ToListAsync();

        model.Entries = await context.Entries
            .AsNoTracking()
            .Where(e => e.WorldId == worldId)
            .OrderBy(e => e.Name)
            .ThenBy(e => e.Id)
            .Take(Paging.DefaultPageSize)
            .Select(e => new EntryListItemViewModel
            {
                Id = e.Id,
                Name = e.Name,
                Summary = e.Summary,
                EntryTypeName = e.EntryType.Name,
                Status = e.Status,
                WorldId = e.WorldId,
                WorldName = e.World.Name,
                CanEdit = role >= WorldRole.Author,
                CanDelete = role >= WorldRole.Author,
                CreatedOn = e.CreatedOn
            })
            .ToListAsync();

        model.Role = role;
        model.CanManage = role == WorldRole.Owner;

        return model;
    }

    public async Task<WorldFormViewModel> GetForEditAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);

        return await context.Worlds
            .AsNoTracking()
            .Where(w => w.Id == worldId)
            .Select(w => new WorldFormViewModel
            {
                Id = w.Id,
                Slug = w.Slug,
                Name = w.Name,
                Description = w.Description,
                Visibility = w.Visibility,
                AllowedOriginsInput = w.AllowedOrigins,
                ShareToken = w.ShareToken
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException(NotFoundMessage(worldId));
    }

    public async Task EditAsync(int worldId, WorldFormViewModel model)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);

        World world = await context.Worlds.FindAsync(worldId)
            ?? throw new NotFoundException(NotFoundMessage(worldId));

        if (!Enum.IsDefined(model.Visibility)
            || !new WorldOriginsAttribute().IsValid(model.AllowedOriginsInput))
        {
            throw new InvalidWorldSettingsException("The world publishing settings are invalid.");
        }

        WorldVisibility previousVisibility = world.Visibility;
        string? previousOrigins = world.AllowedOrigins;
        world.Name = model.Name.Trim();
        world.Description = NormalizeOptional(model.Description);
        world.Visibility = model.Visibility;
        world.AllowedOrigins = WorldOrigin.Normalize(model.AllowedOriginsInput);
        world.ShareToken = model.Visibility == WorldVisibility.Unlisted
            ? world.ShareToken ?? WorldShareToken.Generate()
            : null;
        if (previousVisibility != world.Visibility || previousOrigins != world.AllowedOrigins)
        {
            context.ActivityLogEntries.Add(new ActivityLogEntry
            {
                WorldId = worldId,
                ActorId = currentUser.GetRequiredUserId(),
                Action = "world.publishing_settings_changed",
                Detail = $"Visibility: {previousVisibility} -> {world.Visibility}; Origins changed: {previousOrigins != world.AllowedOrigins}"
            });
        }

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new WorldConcurrencyException();
        }
    }

    public async Task<WorldDeleteViewModel> GetForDeleteAsync(int worldId)
    {
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);

        return await context.Worlds
            .AsNoTracking()
            .Where(w => w.Id == worldId)
            .Select(w => new WorldDeleteViewModel
            {
                Id = w.Id,
                Name = w.Name,
                EntryCount = w.Entries.Count,
                MemberCount = w.Members.Count
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException(NotFoundMessage(worldId));
    }

    public Task DeleteAsync(int worldId) => DeleteCoreAsync(worldId, null);

    internal Task DeleteWithEvictionAsync(int worldId, Func<Task> evict) => DeleteCoreAsync(worldId, evict);

    private async Task DeleteCoreAsync(int worldId, Func<Task>? evict)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await worldAccess.RequireRoleAsync(worldId, WorldRole.Owner);
        string userId = currentUser.GetRequiredUserId();
        World world = await context.Worlds.SingleOrDefaultAsync(item => item.Id == worldId && item.OwnerId == userId)
            ?? throw new NotFoundException(NotFoundMessage(worldId));
        if (!await context.Worlds.AnyAsync(item => item.OwnerId == userId && item.Id != worldId))
            throw new InvalidWorldSettingsException("You must own another active world before deleting this one.");

        if (evict != null) await evict();
        world.DeletedOn = DateTime.UtcNow;
        world.Visibility = WorldVisibility.Private;
        world.ShareToken = null;
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            WorldId = worldId,
            ActorId = userId,
            SubjectUserId = world.OwnerId,
            Action = "world.deleted"
        });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new WorldConcurrencyException();
        }
        await transaction.CommitAsync();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NotFoundMessage(int worldId) => $"World {worldId} was not found.";
}