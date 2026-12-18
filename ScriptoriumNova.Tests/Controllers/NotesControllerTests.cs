using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Notes;

namespace ScriptoriumNova.Tests.Controllers;

public class NotesControllerTests
{
	private readonly INoteService noteService = Substitute.For<INoteService>();
	private readonly IEntryService entryService = Substitute.For<IEntryService>();
	private readonly IContentRenderingService contentRenderingService = Substitute.For<IContentRenderingService>();
	private readonly NotesController controller;

	public NotesControllerTests()
	{
		contentRenderingService.RenderAsync(2, Arg.Any<string?>())
			.Returns(Task.FromResult("<p>Rendered details.</p>"));
		controller = new NotesController(noteService, entryService, contentRenderingService);
	}

	private static NoteFormViewModel ValidNote(int entryId = 5) => new()
	{
		EntryId = entryId,
		Title = "A title",
		Text = "Some note text."
	};

	private static EntryDetailsViewModel Details(int id = 5) => new()
	{
		Id = id,
		Name = "Entry",
		Summary = "A summary of the entry.",
		Details = "**details**",
		WorldId = 2,
		EntryTypeName = "Faction"
	};

	[Fact]
	public async Task Add_UnknownEntry_ReturnsNotFound()
	{
		noteService.EntryExistsAsync(5).Returns(false);

		IActionResult result = await controller.Add(ValidNote());

		Assert.IsType<NotFoundResult>(result);
		await noteService.DidNotReceive().AddAsync(Arg.Any<NoteFormViewModel>());
	}

	[Fact]
	public async Task Add_ValidNote_AddsItAndRedirectsToTheNotesSection()
	{
		noteService.EntryExistsAsync(5).Returns(true);
		noteService.CountByEntryAsync(5).Returns(3);
		NoteFormViewModel note = ValidNote();

		IActionResult result = await controller.Add(note);

		RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
		Assert.Equal("Details", redirect.ActionName);
		Assert.Equal("Entries", redirect.ControllerName);
		Assert.Equal(5, redirect.RouteValues!["id"]);
		Assert.Equal("notes", redirect.Fragment);
		await noteService.Received(1).AddAsync(note);
	}

	[Fact]
	public async Task Add_InvalidModel_ReturnsTheDetailsViewWithTheEnteredNote()
	{
		noteService.EntryExistsAsync(5).Returns(true);
		entryService.GetDetailsAsync(5).Returns(Details());
		controller.ModelState.AddModelError("Title", "Please enter a title.");
		NoteFormViewModel note = ValidNote();

		IActionResult result = await controller.Add(note);

		ViewResult view = Assert.IsType<ViewResult>(result);
		Assert.Equal("~/Views/Entries/Details.cshtml", view.ViewName);
		EntryDetailsViewModel model = Assert.IsType<EntryDetailsViewModel>(view.Model);
		Assert.Same(note, model.NewNote);
		Assert.Equal("<p>Rendered details.</p>", model.RenderedDetails);
		await contentRenderingService.Received(1).RenderAsync(2, "**details**");
		await noteService.DidNotReceive().AddAsync(Arg.Any<NoteFormViewModel>());
	}

	[Fact]
	public async Task Add_InvalidModelAndEntryVanished_ReturnsNotFound()
	{
		noteService.EntryExistsAsync(5).Returns(true);
		entryService.GetDetailsAsync(5).Returns((EntryDetailsViewModel?)null);
		controller.ModelState.AddModelError("Title", "Please enter a title.");

		IActionResult result = await controller.Add(ValidNote());

		Assert.IsType<NotFoundResult>(result);
	}

	[Fact]
	public async Task Add_WhenTheEntryHasTheMaximumNotes_ReturnsTheFormWithAnError()
	{
		noteService.EntryExistsAsync(5).Returns(true);
		noteService.CountByEntryAsync(5).Returns(EntityValidation.Note.MaxNotesPerEntry);
		entryService.GetDetailsAsync(5).Returns(Details());

		IActionResult result = await controller.Add(ValidNote());

		Assert.IsType<ViewResult>(result);
		Assert.False(controller.ModelState.IsValid);
		await noteService.DidNotReceive().AddAsync(Arg.Any<NoteFormViewModel>());
	}

	[Fact]
	public async Task Delete_UnknownNote_ReturnsNotFound()
	{
		noteService.DeleteAsync(9).Returns((int?)null);

		IActionResult result = await controller.Delete(9);

		Assert.IsType<NotFoundResult>(result);
	}

	[Fact]
	public async Task Delete_ExistingNote_RedirectsToItsEntry()
	{
		noteService.DeleteAsync(9).Returns(5);

		IActionResult result = await controller.Delete(9);

		RedirectToActionResult redirect = Assert.IsType<RedirectToActionResult>(result);
		Assert.Equal("Details", redirect.ActionName);
		Assert.Equal("Entries", redirect.ControllerName);
		Assert.Equal(5, redirect.RouteValues!["id"]);
		Assert.Equal("notes", redirect.Fragment);
	}
}