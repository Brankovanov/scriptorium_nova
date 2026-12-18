using Scriptorium_Nova.Web.ViewModels.Comments;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface ICommentService
{
    Task AddAsync(CommentFormViewModel model);

    Task<int?> DeleteAsync(int id);
}
