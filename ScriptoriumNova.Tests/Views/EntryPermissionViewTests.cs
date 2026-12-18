using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Controllers;
using Scriptorium_Nova.Web.Services.Interfaces;
using Scriptorium_Nova.Web.ViewModels.Entries;
using Scriptorium_Nova.Web.ViewModels.Notes;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Views;

public sealed class EntryPermissionViewTests : IAsyncLifetime
{
    private readonly TestViewRenderer renderer = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await renderer.DisposeAsync();

    private static EntryDetailsViewModel Details(bool canWrite, int noteCount = 1) => new()
    {
        Id = 5,
        Name = "North Watch",
        Summary = "An entry summary.",
        Details = "**entry details**",
        RenderedDetails = "<p><strong>entry details</strong></p>",
        WorldId = 2,
        WorldName = "Test world",
        EntryTypeName = "Faction",
        Tags = ["ancient", "magic"],
        CanEdit = canWrite,
        CanDelete = canWrite,
        CanAddNote = canWrite,
        NewNote = new NoteFormViewModel { EntryId = 5 },
        Notes = Enumerable.Range(1, noteCount).Select(id => new NoteViewModel
        {
            Id = id,
            Title = $"Note {id}",
            Text = "Visible note text.",
            CanDelete = canWrite
        }).ToList()
    };

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Card_OnlyRendersPermittedActions(bool canEdit, bool canDelete)
    {
        EntryListItemViewModel model = new()
        {
            Id = 5,
            Name = "North Watch",
            Summary = "An entry summary.",
            WorldId = 2,
            WorldName = "Test world",
            EntryTypeName = "Faction",
            Tags = ["ancient", "magic"],
            CanEdit = canEdit,
            CanDelete = canDelete
        };

        string html = await renderer.RenderAsync("/Views/Shared/_EntryCard.cshtml", model);

        Assert.Equal(canEdit, html.Contains(">Edit</a>", StringComparison.Ordinal));
        Assert.Equal(canDelete, html.Contains(">Delete</a>", StringComparison.Ordinal));
        Assert.Contains(">Details</a>", html);
        Assert.Contains("Test world</a>", html);
        Assert.Contains(">Draft</span>", html);
        Assert.Contains("North Watch", html);
        Assert.Contains("ancient", html);
        Assert.Contains("magic", html);
        Assert.DoesNotContain("<form", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Details_RelationshipsAreReadableButMutationsAreWriterOnly(bool canWrite)
    {
        EntryDetailsViewModel model = Details(canWrite);
        model.Relationships =
        [
            new EntryRelationshipViewModel
            {
                RelationshipId = 12,
                RelatedEntryId = 8,
                RelatedEntryName = "North Harbor",
                RelatedEntryTypeName = "Location",
                RelationshipTypeName = "based in",
                IsOutgoing = true
            }
        ];
        model.RelationshipOptions =
        [
            new EntryRelationshipTypeOptionViewModel
            {
                Id = 4,
                Name = "based in",
                Targets = [new EntryRelationshipTargetViewModel
                {
                    Id = 8,
                    Name = "North Harbor",
                    EntryTypeName = "Location"
                }]
            }
        ];

        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml", model);

        Assert.Contains("North Harbor", html);
        Assert.Equal(canWrite, html.Contains("Remove connection", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains("Add a relationship", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Details_ShowsMutationsOnlyForWritersAndKeepsContentReadable(bool canWrite)
    {
        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml", Details(canWrite));

        Assert.Equal(canWrite, html.Contains(">Edit</a>", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains(">Delete</a>", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains("Add a note", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains(">Remove</button>", StringComparison.Ordinal));
        Assert.Contains("Add comment", html);
        Assert.Contains("Visible note text.", html);
        Assert.Contains(">Draft</span>", html);
        Assert.Contains("ancient", html);
        Assert.Contains("magic", html);
        Assert.Contains("Test world</a>", html);
        Assert.Contains("<strong>entry details</strong>", html);
        Assert.Contains("More entries in this world</a>", html);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Details_EntryLinksRespectIndependentPermissions(bool canEdit, bool canDelete)
    {
        EntryDetailsViewModel model = Details(false);
        model.CanEdit = canEdit;
        model.CanDelete = canDelete;

        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml", model);

        Assert.Equal(canEdit, html.Contains(">Edit</a>", StringComparison.Ordinal));
        Assert.Equal(canDelete, html.Contains(">Delete</a>", StringComparison.Ordinal));
        Assert.DoesNotContain("Add a note", html);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(19, true)]
    [InlineData(20, false)]
    [InlineData(21, false)]
    public async Task Details_NoteLimitHidesOnlyAddFormAndKeepsRemovalAvailable(int count, bool showsForm)
    {
        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml", Details(true, count));

        Assert.Equal(showsForm, html.Contains("Add a note", StringComparison.Ordinal));
        Assert.Equal(!showsForm, html.Contains("reached the limit of 20 notes", StringComparison.Ordinal));
        Assert.Equal(count > 0, html.Contains(">Remove</button>", StringComparison.Ordinal));
        Assert.Contains($"Notes ({count}/{EntityValidation.Note.MaxNotesPerEntry})", html);
        Assert.Contains(">Edit</a>", html);
        Assert.Contains(">Delete</a>", html);
        if (count == 0)
        {
            Assert.Contains("No notes yet.", html);
        }
    }

    [Fact]
    public async Task Details_ReaderAtLimitCanCommentButHasNoNoteMutationControls()
    {
        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml",
            Details(false, EntityValidation.Note.MaxNotesPerEntry));

        Assert.Contains("Add comment", html);
        Assert.DoesNotContain("Add a note", html);
        Assert.DoesNotContain(">Remove</button>", html);
        Assert.DoesNotContain("Remove a note before adding another", html);
        Assert.Contains("Visible note text.", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoteItem_OnlyRendersRemovalFormWhenPermitted(bool canDelete)
    {
        NoteViewModel note = new() { Id = 7, Title = "A title", Text = "A note body", CanDelete = canDelete };

        string html = await renderer.RenderAsync("/Views/Shared/_NoteItem.cshtml", note);

        Assert.Equal(canDelete, html.Contains("<form", StringComparison.Ordinal));
        Assert.Equal(canDelete, html.Contains(">Remove</button>", StringComparison.Ordinal));
        Assert.Equal(canDelete, html.Contains("__RequestVerificationToken", StringComparison.Ordinal));
        Assert.Contains("A title", html);
        Assert.Contains("A note body", html);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(true, 20)]
    [InlineData(false, 1)]
    public async Task InvalidNoteSubmission_RetainsPermissionsAndVisibleValidation(bool canWrite, int count)
    {
        INoteService notes = Substitute.For<INoteService>();
        IEntryService entries = Substitute.For<IEntryService>();
        IContentRenderingService contentRendering = Substitute.For<IContentRenderingService>();
        contentRendering.RenderAsync(2, Arg.Any<string?>()).Returns(Task.FromResult("<p><strong>entry details</strong></p>"));
        notes.EntryExistsAsync(5).Returns(true);
        EntryDetailsViewModel details = Details(canWrite, count);
        entries.GetDetailsAsync(5).Returns(details);
        NotesController controller = new(notes, entries, contentRendering);
        controller.ModelState.AddModelError("Title", "Please enter a title.");
        NoteFormViewModel posted = new() { EntryId = 5, Title = "", Text = "Keep my entered text" };

        ViewResult result = Assert.IsType<ViewResult>(await controller.Add(posted));
        EntryDetailsViewModel model = Assert.IsType<EntryDetailsViewModel>(result.Model);
        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml", model, controller.ModelState);

        Assert.Same(details, model);
        Assert.Same(posted, model.NewNote);
        Assert.Contains("Please enter a title.", html);
        Assert.Equal(canWrite && count < EntityValidation.Note.MaxNotesPerEntry,
            html.Contains("Add a note", StringComparison.Ordinal));
        Assert.Equal(canWrite, html.Contains(">Remove</button>", StringComparison.Ordinal));
        if (canWrite && count < EntityValidation.Note.MaxNotesPerEntry)
        {
            Assert.Contains("Keep my entered text", html);
        }
        await notes.DidNotReceive().AddAsync(Arg.Any<NoteFormViewModel>());
    }

    [Fact]
    public async Task LimitRejection_ShowsControllerErrorWhenAddFormIsHidden()
    {
        INoteService notes = Substitute.For<INoteService>();
        IEntryService entries = Substitute.For<IEntryService>();
        IContentRenderingService contentRendering = Substitute.For<IContentRenderingService>();
        contentRendering.RenderAsync(2, Arg.Any<string?>()).Returns(Task.FromResult("<p><strong>entry details</strong></p>"));
        notes.EntryExistsAsync(5).Returns(true);
        notes.CountByEntryAsync(5).Returns(EntityValidation.Note.MaxNotesPerEntry);
        entries.GetDetailsAsync(5).Returns(Details(true, EntityValidation.Note.MaxNotesPerEntry));
        NotesController controller = new(notes, entries, contentRendering);

        ViewResult result = Assert.IsType<ViewResult>(await controller.Add(new NoteFormViewModel
        {
            EntryId = 5,
            Title = "A valid title",
            Text = "Some note text."
        }));
        EntryDetailsViewModel model = Assert.IsType<EntryDetailsViewModel>(result.Model);
        string html = await renderer.RenderAsync("/Views/Entries/Details.cshtml", model, controller.ModelState);

        Assert.Contains("An entry can have at most 20 notes.", html);
        Assert.Contains("Remove a note before adding another", html);
        Assert.DoesNotContain("Add a note", html);
        Assert.Contains(">Remove</button>", html);
        await notes.DidNotReceive().AddAsync(Arg.Any<NoteFormViewModel>());
    }
}
