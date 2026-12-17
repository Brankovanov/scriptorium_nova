using Microsoft.AspNetCore.Mvc;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.ViewComponents;

public class ActiveWorldNavigationViewComponent : ViewComponent
{
    private readonly IActiveWorldService activeWorld;

    public ActiveWorldNavigationViewComponent(IActiveWorldService activeWorld)
    {
        this.activeWorld = activeWorld;
    }

    public async Task<IViewComponentResult> InvokeAsync() => View(await activeWorld.GetSelectionAsync());
}
