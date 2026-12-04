using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Scriptorium_Nova.Web.Controllers;

namespace ScriptoriumNova.Tests.Infrastructure;

public sealed class TestViewRenderer : IAsyncDisposable
{
    private readonly WebApplication application;

    public TestViewRenderer(Action<IServiceCollection>? configureServices = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(EntriesController).Assembly.GetName().Name
        });
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(EntriesController).Assembly);
        List<EndpointDataSource> sources = [];
        // Publish attribute routes without starting a web server for view-only tests.
        builder.Services.AddSingleton<EndpointDataSource>(_ => new CompositeEndpointDataSource(sources));
        configureServices?.Invoke(builder.Services);
        application = builder.Build();
        application.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        sources.AddRange(((IEndpointRouteBuilder)application).DataSources);
    }

    public async Task<string> RenderAsync<TModel>(string viewPath, TModel model, ModelStateDictionary? modelState = null,
        ClaimsPrincipal? user = null, bool isMainPage = false, int statusCode = StatusCodes.Status200OK,
        string controllerName = "Entries", string actionName = "Details")
    {
        using IServiceScope scope = application.Services.CreateScope();
        DefaultHttpContext httpContext = new() { RequestServices = scope.ServiceProvider };
        httpContext.Response.StatusCode = statusCode;
        if (user != null)
        {
            httpContext.User = user;
        }
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");
        httpContext.SetEndpoint(new Endpoint(null, EndpointMetadataCollection.Empty, "View rendering"));
        RouteData routeData = new();
        routeData.Values["controller"] = controllerName;
        routeData.Values["action"] = actionName;
        ActionContext actionContext = new(httpContext, routeData, new ActionDescriptor(), modelState ?? new ModelStateDictionary());
        ICompositeViewEngine engine = scope.ServiceProvider.GetRequiredService<ICompositeViewEngine>();
        ViewEngineResult result = engine.GetView(null, viewPath, isMainPage);
        if (!result.Success)
        {
            throw new InvalidOperationException($"View '{viewPath}' was not found. Searched: {string.Join(", ", result.SearchedLocations)}");
        }

        ViewDataDictionary<TModel> viewData = new(new EmptyModelMetadataProvider(), actionContext.ModelState) { Model = model };
        TempDataDictionary tempData = new(httpContext, scope.ServiceProvider.GetRequiredService<ITempDataProvider>());
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        ViewContext context = new(actionContext, result.View, viewData, tempData, writer, new HtmlHelperOptions());
        await result.View.RenderAsync(context);
        return writer.ToString();
    }

    public ValueTask DisposeAsync() => application.DisposeAsync();
}
