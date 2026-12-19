using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Attributes;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.ViewModels.EntryTypes;
using Scriptorium_Nova.Web.ViewModels.Worlds;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryFormViewModel
{
    [Required(ErrorMessage = "Please enter a name.")]
    [StringLength(
        EntityValidation.Entry.NameMaxLength,
        MinimumLength = EntityValidation.Entry.NameMinLength,
        ErrorMessage = "Name must be between {2} and {1} characters.")]
    [MustContainLetter]
    public string Name { get; set; } = null!;

    [Required(ErrorMessage = "Please enter a summary.")]
    [StringLength(
        EntityValidation.Entry.SummaryMaxLength,
        MinimumLength = EntityValidation.Entry.SummaryMinLength,
        ErrorMessage = "Summary must be between {2} and {1} characters.")]
    public string Summary { get; set; } = null!;

    [StringLength(
        EntityValidation.Entry.DetailsMaxLength,
        ErrorMessage = "Details cannot exceed {1} characters.")]
    public string? Details { get; set; }

    [EnumDataType(typeof(EntryStatus))]
    [Display(Name = "Status")]
    public EntryStatus Status { get; set; } = EntryStatus.Draft;

    [Display(Name = "Published to public site")]
    public bool IsPublished { get; set; }

    [Display(Name = "Era")]
    public int? TimelineEra { get; set; }

    [Display(Name = "Year")]
    public int? TimelineYear { get; set; }

    [Display(Name = "Month")]
    [Range(1, 12, ErrorMessage = "Month must be between 1 and 12.")]
    public int? TimelineMonth { get; set; }

    [Display(Name = "Day")]
    [Range(1, 31, ErrorMessage = "Day must be between 1 and 31.")]
    public int? TimelineDay { get; set; }

    [Display(Name = "Change note (optional)")]
    [StringLength(EntityValidation.EntryRevision.ChangeNoteMaxLength)]
    public string? ChangeNote { get; set; }

    public Guid? RowVersion { get; set; }

    public bool CanPublish { get; set; }

    [Display(Name = "Type")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a type.")]
    public int EntryTypeId { get; set; }

    [Display(Name = "World")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a world.")]
    public int WorldId { get; set; }

    [StringLength(EntityValidation.Tag.InputMaxLength)]
    [TagList]
    [Display(Name = "Tags (comma separated)")]
    public string? TagInput { get; set; }

    public IEnumerable<WorldListItemViewModel> Worlds { get; set; } = new List<WorldListItemViewModel>();

    public IEnumerable<EntryTypeSelectViewModel> EntryTypes { get; set; } = new List<EntryTypeSelectViewModel>();

    public IReadOnlyList<EntryAttributeInputViewModel> AttributeInputs { get; set; } = [];
}