using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.ViewModels.Comments;

public class CommentFormViewModel
{
    public int EntryId { get; set; }

    [Required(ErrorMessage = "Please enter a comment.")]
    [StringLength(EntityValidation.Comment.TextMaxLength)]
    public string Text { get; set; } = null!;
}
