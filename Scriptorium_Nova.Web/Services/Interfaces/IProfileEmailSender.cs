namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IProfileEmailSender
{
    bool IsConfigured { get; }
    Task SendEmailChangeAsync(string email, string token);
}
