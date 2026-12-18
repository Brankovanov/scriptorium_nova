using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Entries;

public class EntryPreviewRequestViewModel
{
    [StringLength(
        EntityValidation.Entry.DetailsMaxLength,
        ErrorMessage = "Details cannot exceed {1} characters.")]
    public string? Details { get; set; }
}
