using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.ViewComponents;

public class EntryCreationNavigationViewComponent : ViewComponent
{
    private readonly IWorldNavigationService worldNavigation;

    public EntryCreationNavigationViewComponent(IWorldNavigationService worldNavigation)
    {
        this.worldNavigation = worldNavigation;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        bool canCreate = (await worldNavigation.GetWorldsAsync())
            .Any(world => world.Role >= WorldRole.Author);
        return View(canCreate);
    }
}
