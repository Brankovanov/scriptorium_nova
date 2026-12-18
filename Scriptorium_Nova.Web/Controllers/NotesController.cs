using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Notes;
using Microsoft.AspNetCore.Authorization;

namespace Scriptorium_Nova.Web.Controllers;

[Authorize]
public class NotesController : Controller
{
    private readonly INoteService noteService;
    private readonly IEntryService entryService;
    private readonly IContentRenderingService contentRenderingService;

    public NotesController(
        INoteService noteService,
        IEntryService entryService,
        IContentRenderingService contentRenderingService)
    {
        this.noteService = noteService;
        this.entryService = entryService;
        this.contentRenderingService = contentRenderingService;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(NoteFormViewModel model)
    {
        if (!await noteService.EntryExistsAsync(model.EntryId))
        {
            return NotFound();
        }

        if (ModelState.IsValid &&
            await noteService.CountByEntryAsync(model.EntryId) >= EntityValidation.Note.MaxNotesPerEntry)
        {
            ModelState.AddModelError(
                string.Empty,
                $"An entry can have at most {EntityValidation.Note.MaxNotesPerEntry} notes.");
        }

        if (!ModelState.IsValid)
        {
            EntryDetailsViewModel? details = await entryService.GetDetailsAsync(model.EntryId);

            if (details == null)
            {
                return NotFound();
            }

            details.NewNote = model;
            details.RenderedDetails = await contentRenderingService.RenderAsync(details.WorldId, details.Details);

            return View("~/Views/Entries/Details.cshtml", details);
        }

        await noteService.AddAsync(model);

        return RedirectToAction("Details", "Entries", new { id = model.EntryId }, "notes");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        int? entryId = await noteService.DeleteAsync(id);

        if (entryId == null)
        {
            return NotFound();
        }

        return RedirectToAction("Details", "Entries", new { id = entryId.Value }, "notes");
    }
}