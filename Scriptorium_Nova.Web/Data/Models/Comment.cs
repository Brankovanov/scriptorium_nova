using System.ComponentModel.DataAnnotations;
using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Data.Models;

public class Comment
{
    public int Id { get; set; }

    public int EntryId { get; set; }

    public Entry Entry { get; set; } = null!;

    [Required]
    public string AuthorId { get; set; } = null!;

    public ApplicationUser Author { get; set; } = null!;

    [Required]
    [StringLength(EntityValidation.Comment.TextMaxLength)]
    public string Text { get; set; } = null!;

    public DateTime CreatedOn { get; set; }
}
