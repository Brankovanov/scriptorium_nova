using System.Security.Claims;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        this.httpContextAccessor = httpContextAccessor;
    }

    public string? UserId =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public bool IsAuthenticated =>
        httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public string GetRequiredUserId() =>
        UserId ?? throw new ForbiddenException("You must be signed in to do that.");

    public bool IsInRole(string role) =>
    httpContextAccessor.HttpContext?.User.IsInRole(role) ?? false;
}