namespace Scriptorium_Nova.Web.ViewModels.Comments;

public class CommentViewModel
{
    public int Id { get; set; }

    public string AuthorName { get; set; } = null!;

    public string Text { get; set; } = null!;

    public DateTime CreatedOn { get; set; }

    public bool CanDelete { get; set; }
}
