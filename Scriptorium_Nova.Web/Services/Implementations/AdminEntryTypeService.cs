using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Admin;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class AdminEntryTypeService : AdminServiceBase, IAdminEntryTypeService
{
	private readonly ApplicationDbContext context;

	public AdminEntryTypeService(ApplicationDbContext context, ICurrentUserService currentUser)
		: base(currentUser)
	{
		this.context = context;
	}

	public async Task<IEnumerable<AdminEntryTypeListItemViewModel>> GetAllAsync()
	{
		EnsureAdministrator();

		return await OwnedTypes()
			.AsNoTracking()
			.OrderBy(t => t.World.Name).ThenBy(t => t.Name)
			.Select(t => new AdminEntryTypeListItemViewModel
			{
				Id = t.Id,
				Name = t.Name,
				Description = t.Description,
				WorldName = t.World.Name,
				EntriesCount = t.Entries.Count
			})
			.ToListAsync();
	}

	public async Task<AdminEntryTypeFormViewModel> GetForEditAsync(int id)
	{
		EnsureAdministrator();

		return await OwnedTypes()
			.AsNoTracking()
			.Where(t => t.Id == id)
			.Select(t => new AdminEntryTypeFormViewModel
			{
				Id = t.Id,
				Name = t.Name,
				WorldId = t.WorldId,
				Description = t.Description
			})
			.FirstOrDefaultAsync()
			?? throw new NotFoundException($"Entry type {id} was not found.");
	}

	public async Task<ServiceResult> CreateAsync(AdminEntryTypeFormViewModel model)
	{
		EnsureAdministrator();

		if (!await context.Worlds.AnyAsync(world => world.Id == model.WorldId && world.OwnerId == CurrentUserId))
		{
			throw new ForbiddenException("Only the world owner can manage its entry types.");
		}

		string name = model.Name.Trim();

		if (await NameTakenAsync(name, model.WorldId, excludedId: null))
		{
			return ServiceResult.Failure($"An entry type named '{name}' already exists.");
		}

		context.EntryTypes.Add(new EntryType
		{
			Name = name,
			NameNormalized = UniqueNameNormalizer.Normalize(name),
			WorldId = model.WorldId,
			Description = NormalizeOptional(model.Description)
		});

		await context.SaveChangesAsync();

		return ServiceResult.Success();
	}

	public async Task<ServiceResult> EditAsync(int id, AdminEntryTypeFormViewModel model)
	{
		EnsureAdministrator();

		EntryType type = await OwnedTypes().SingleOrDefaultAsync(type => type.Id == id)
			?? throw new NotFoundException($"Entry type {id} was not found.");

		string name = model.Name.Trim();

		if (await NameTakenAsync(name, type.WorldId, excludedId: id))
		{
			return ServiceResult.Failure($"An entry type named '{name}' already exists.");
		}

		type.Name = name;
		type.NameNormalized = UniqueNameNormalizer.Normalize(name);
		type.Description = NormalizeOptional(model.Description);

		await context.SaveChangesAsync();

		return ServiceResult.Success();
	}

	public async Task<AdminEntryTypeDeleteViewModel> GetForDeleteAsync(int id)
	{
		EnsureAdministrator();

		return await OwnedTypes()
			.AsNoTracking()
			.Where(t => t.Id == id)
			.Select(t => new AdminEntryTypeDeleteViewModel
			{
				Id = t.Id,
				Name = t.Name,
				EntriesCount = t.Entries.Count
			})
			.FirstOrDefaultAsync()
			?? throw new NotFoundException($"Entry type {id} was not found.");
	}

	public async Task<ServiceResult> DeleteAsync(int id)
	{
		EnsureAdministrator();

		EntryType type = await OwnedTypes().SingleOrDefaultAsync(type => type.Id == id)
			?? throw new NotFoundException($"Entry type {id} was not found.");

		int usage = await context.Entries.CountAsync(e => e.EntryTypeId == id);

		if (usage > 0)
		{
			return ServiceResult.Failure(
				$"'{type.Name}' is used by {usage} entr{(usage == 1 ? "y" : "ies")} and cannot be deleted.");
		}

		context.EntryTypes.Remove(type);
		await context.SaveChangesAsync();

		return ServiceResult.Success();
	}

	private IQueryable<EntryType> OwnedTypes() => context.EntryTypes.Where(type => type.World.OwnerId == CurrentUserId);

	private Task<bool> NameTakenAsync(string name, int worldId, int? excludedId)
	{
		string normalized = UniqueNameNormalizer.Normalize(name);

		return context.EntryTypes.AnyAsync(t =>
			t.WorldId == worldId && t.NameNormalized == normalized && (excludedId == null || t.Id != excludedId));
	}

	private static string? NormalizeOptional(string? value) =>
		string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}