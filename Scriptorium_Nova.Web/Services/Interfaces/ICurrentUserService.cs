namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface ICurrentUserService
{
    string? UserId { get; }

    bool IsAuthenticated { get; }

    string GetRequiredUserId();

    bool IsInRole(string role);
}