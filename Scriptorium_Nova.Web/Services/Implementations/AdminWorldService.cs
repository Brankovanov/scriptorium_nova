using System.Data;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class AdminWorldService : AdminServiceBase, IAdminWorldService
{
	private readonly ApplicationDbContext context;

	public AdminWorldService(ApplicationDbContext context, ICurrentUserService currentUser)
		: base(currentUser)
	{
		this.context = context;
	}

	public async Task<IEnumerable<AdminWorldListItemViewModel>> GetAllAsync()
	{
		EnsureAdministrator();

		return await context.Worlds
			.AsNoTracking()
			.OrderBy(w => w.Name)
			.Select(w => new AdminWorldListItemViewModel
			{
				Id = w.Id,
				Name = w.Name,
				OwnerName = w.Owner.DisplayName,
				OwnerEmail = w.Owner.Email,
				MembersCount = w.Members.Count,
				EntriesCount = w.Entries.Count,
				CreatedOn = w.CreatedOn
			})
			.ToListAsync();
	}

	public async Task<AdminWorldDeleteViewModel> GetForDeleteAsync(int id)
	{
		EnsureAdministrator();

		return await context.Worlds
			.AsNoTracking()
			.Where(w => w.Id == id)
			.Select(w => new AdminWorldDeleteViewModel
			{
				Id = w.Id,
				Name = w.Name,
				OwnerName = w.Owner.DisplayName,
				MembersCount = w.Members.Count,
				EntriesCount = w.Entries.Count
			})
			.FirstOrDefaultAsync()
			?? throw new NotFoundException($"World {id} was not found.");
	}

	public Task<ServiceResult> DeleteAsync(int id) => DeleteCoreAsync(id, null);

	internal Task<ServiceResult> DeleteWithEvictionAsync(int id, Func<Task> evict) => DeleteCoreAsync(id, evict);

	private async Task<ServiceResult> DeleteCoreAsync(int id, Func<Task>? evict)
	{
		EnsureAdministrator();

		await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
		World world = await context.Worlds.SingleOrDefaultAsync(item => item.Id == id)
			?? throw new NotFoundException($"World {id} was not found.");

		int ownedByOwner = await context.Worlds.CountAsync(w => w.OwnerId == world.OwnerId);

		if (ownedByOwner <= 1)
		{
			return ServiceResult.Failure(
				"This is the only world its owner has, so it cannot be deleted.");
		}

		if (evict != null) await evict();
		world.DeletedOn = DateTime.UtcNow;
		world.Visibility = WorldVisibility.Private;
		world.ShareToken = null;
		context.ActivityLogEntries.Add(new ActivityLogEntry
		{
			WorldId = id,
			ActorId = CurrentUserId,
			SubjectUserId = world.OwnerId,
			Action = "world.deleted_by_admin"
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

		return ServiceResult.Success();
	}
}