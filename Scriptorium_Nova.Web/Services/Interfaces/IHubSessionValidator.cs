using System.Security.Claims;

namespace Scriptorium_Nova.Web.Services.Interfaces;

public interface IHubSessionValidator
{
    Task<bool> IsValidAsync(ClaimsPrincipal? principal);
}
