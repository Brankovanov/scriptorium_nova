using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Microsoft.AspNetCore.Authorization;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
public class EntriesController : Controller
{
    private readonly IEntryService entryService;
    private readonly IEntryTypeService entryTypeService;
    private readonly IWorldService worldService;
    private readonly IWorldNavigationService worldNavigation;
    private readonly IActiveWorldService activeWorld;
    private readonly IRelationshipService relationshipService;
    private readonly IContentRenderingService contentRenderingService;
    private readonly IEntryMediaService entryMediaService;
    private readonly ICustomAttributeService customAttributes;

    public EntriesController(
        IEntryService entryService,
        IEntryTypeService entryTypeService,
        IWorldService worldService,
        IWorldNavigationService worldNavigation,
        IActiveWorldService activeWorld,
        IRelationshipService relationshipService,
        IContentRenderingService contentRenderingService,
        IEntryMediaService entryMediaService,
        ICustomAttributeService customAttributes)
    {
        this.entryService = entryService;
        this.entryTypeService = entryTypeService;
        this.worldService = worldService;
        this.worldNavigation = worldNavigation;
        this.activeWorld = activeWorld;
        this.relationshipService = relationshipService;
        this.contentRenderingService = contentRenderingService;
        this.entryMediaService = entryMediaService;
        this.customAttributes = customAttributes;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] EntryQuery query)
    {
        if (!query.WorldId.HasValue && !query.AllWorlds)
        {
            query.WorldId = await activeWorld.GetActiveWorldIdAsync();
        }

        query.AllWorlds = query.AllWorlds && !query.WorldId.HasValue;
        EntryIndexViewModel model = new EntryIndexViewModel
        {
            Entries = await entryService.GetPagedAsync(query),
            EntryTypes = await entryTypeService.GetAllAsync(),
            SearchTerm = query.SearchTerm,
            Tag = query.Tag,
            Status = query.Status,
            EntryTypeId = query.EntryTypeId,
            WorldId = query.WorldId,
            AllWorlds = query.AllWorlds,
            Worlds = await worldNavigation.GetWorldsAsync(),
            Sort = query.Sort
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        EntryDetailsViewModel? model = await GetDetailsAsync(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DetailsFragment(int id)
    {
        EntryDetailsViewModel? model = await GetDetailsAsync(id);
        return model == null
            ? NotFound()
            : PartialView("_EntryDetailsFragment", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRelationship(int sourceEntryId, int targetEntryId, int relationshipTypeId)
    {
        await relationshipService.AddAsync(sourceEntryId, targetEntryId, relationshipTypeId);
        return RedirectToAction(nameof(Details), new { id = sourceEntryId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveRelationship(int entryId, int relationshipId)
    {
        if (!await relationshipService.RemoveAsync(relationshipId))
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Details), new { id = entryId });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? worldId = null)
    {
        EntryFormViewModel model = new EntryFormViewModel { WorldId = worldId ?? 0 };
        await PopulateFormAsync(model);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EntryFormViewModel model)
    {
        await PopulateFormAsync(model);
        ValidateWorld(model);

        if (ModelState.IsValid)
        {
            if (!model.EntryTypes.Any(type => type.Id == model.EntryTypeId && type.WorldId == model.WorldId))
            {
                ModelState.AddModelError(nameof(model.EntryTypeId), "Please select a type belonging to the selected world.");
            }
            else if (await entryService.NameExistsInTypeAsync(model.Name, model.EntryTypeId, model.WorldId))
            {
                ModelState.AddModelError(nameof(model.Name), "An entry with this name already exists in the selected world and type.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        int id = await entryService.CreateAsync(model);
        ServiceResult attributeResult = await customAttributes.SaveAsync(id, model.EntryTypeId, model.WorldId, model.AttributeInputs);
        if (!attributeResult.Succeeded)
        {
            ModelState.AddModelError(string.Empty, attributeResult.Error!);
            await PopulateFormAsync(model);
            model.AttributeInputs = await customAttributes.GetInputsAsync(model.EntryTypeId, model.WorldId, id);
            return View(model);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        EntryFormViewModel? model = await entryService.GetForEditAsync(id);

        if (model == null)
        {
            return NotFound();
        }

        await PopulateFormAsync(model, id);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EntryFormViewModel model)
    {
        await PopulateFormAsync(model, id);
        ValidateWorld(model);

        if (ModelState.IsValid)
        {
            if (!model.EntryTypes.Any(type => type.Id == model.EntryTypeId && type.WorldId == model.WorldId))
            {
                ModelState.AddModelError(nameof(model.EntryTypeId), "Please select a type belonging to the selected world.");
            }
            else if (await entryService.NameExistsInTypeAsync(model.Name, model.EntryTypeId, model.WorldId, id))
            {
                ModelState.AddModelError(nameof(model.Name), "An entry with this name already exists in the selected world and type.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!model.RowVersion.HasValue)
        {
            ModelState.AddModelError(string.Empty, "The entry version is missing. Reload the page and try again.");
            return View(model);
        }

        try
        {
            bool edited = await entryService.EditAsync(id, model);
            if (!edited)
            {
                return NotFound();
            }
        }
        catch (EntryConcurrencyException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return View(model);
        }

        ServiceResult attributeResult = await customAttributes.SaveAsync(id, model.EntryTypeId, model.WorldId, model.AttributeInputs);
        if (!attributeResult.Succeeded)
        {
            ModelState.AddModelError(string.Empty, attributeResult.Error!);
            await PopulateFormAsync(model);
            model.AttributeInputs = await customAttributes.GetInputsAsync(model.EntryTypeId, model.WorldId, id);
            return View(model);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> History(int id)
    {
        EntryRevisionHistoryViewModel? model = await entryService.GetRevisionHistoryAsync(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Compare(int id, int revisionId)
    {
        EntryRevisionCompareViewModel? model = await entryService.CompareRevisionAsync(id, revisionId);
        return model == null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, int revisionId)
    {
        if (!await entryService.RestoreRevisionAsync(id, revisionId))
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        EntryDeleteViewModel? model = await entryService.GetForDeleteAsync(id);

        if (model == null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost, ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        bool deleted = await entryService.DeleteAsync(id);

        if (!deleted)
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<EntryDetailsViewModel?> GetDetailsAsync(int id)
    {
        EntryDetailsViewModel? model = await entryService.GetDetailsAsync(id);
        if (model == null)
        {
            return null;
        }

        model.RenderedDetails = await contentRenderingService.RenderAsync(model.WorldId, model.Details);
        model.Relationships = await relationshipService.GetForEntryAsync(id);
        model.Media = await entryMediaService.GetForEntryAsync(model.WorldId, id);
        model.Attributes = await customAttributes.GetDisplayAsync(id);
        if (model.CanEdit)
        {
            model.RelationshipOptions = await relationshipService.GetAddOptionsAsync(id);
        }

        return model;
    }

    private async Task PopulateFormAsync(EntryFormViewModel model, int? entryId = null)
    {
        model.Worlds = (await worldService.GetMineAsync())
            .Where(world => world.Role >= WorldRole.Author)
            .ToList();
        model.EntryTypes = (await entryTypeService.GetAllAsync())
            .Where(type => model.Worlds.Any(world => world.Id == type.WorldId))
            .ToList();
        model.CanPublish = model.Worlds.Any(world =>
            world.Id == model.WorldId && world.Role == WorldRole.Owner);
        if (model.EntryTypeId > 0 && model.WorldId > 0)
        {
            model.AttributeInputs = await customAttributes.GetInputsAsync(model.EntryTypeId, model.WorldId, entryId);
        }
    }

    private void ValidateWorld(EntryFormViewModel model)
    {
        if (!model.Worlds.Any(world => world.Id == model.WorldId))
        {
            ModelState.AddModelError(nameof(model.WorldId), "Please select a world you can write in.");
        }
    }
}