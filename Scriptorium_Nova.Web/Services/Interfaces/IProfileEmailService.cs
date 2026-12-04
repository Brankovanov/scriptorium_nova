using Scriptorium_Nova.Web.Common;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IProfileEmailService
{
    bool IsAvailable { get; }
    Task<ServiceResult> RequestChangeAsync(string newEmail, string currentPassword);
    Task<ServiceResult> ConfirmChangeAsync(string email, string code);
}
