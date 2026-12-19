using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.ViewModels.Comments;
using Scriptorium_Nova.Web.ViewModels.Notes;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryDetailsViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Summary { get; set; } = null!;

    public string? Details { get; set; }

    public string RenderedDetails { get; set; } = string.Empty;

    public EntryStatus Status { get; set; } = EntryStatus.Draft;

    public bool IsPublished { get; set; }

    public int? TimelineEra { get; set; }

    public int? TimelineYear { get; set; }

    public int? TimelineMonth { get; set; }

    public int? TimelineDay { get; set; }

    public IReadOnlyList<EntryAttributeInputViewModel> Attributes { get; set; } = [];

    public bool CanPublish { get; set; }

    public DateTime CreatedOn { get; set; }

    public int EntryTypeId { get; set; }

    public string EntryTypeName { get; set; } = null!;

    public int WorldId { get; set; }

    public string WorldName { get; set; } = null!;

    public bool CanEdit { get; set; }

    public bool CanDelete { get; set; }

    public bool CanAddNote { get; set; }

    public NoteFormViewModel NewNote { get; set; } = new NoteFormViewModel();

    public IEnumerable<NoteViewModel> Notes { get; set; } = new List<NoteViewModel>();

    public CommentFormViewModel NewComment { get; set; } = new();

    public IReadOnlyList<CommentViewModel> Comments { get; set; } = [];

    public IReadOnlyList<EntryRelationshipViewModel> Relationships { get; set; } = [];

    public IReadOnlyList<EntryRelationshipTypeOptionViewModel> RelationshipOptions { get; set; } = [];

    public IReadOnlyList<string> Tags { get; set; } = [];

    public IReadOnlyList<EntryMediaViewModel> Media { get; set; } = [];
}
