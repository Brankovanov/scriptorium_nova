using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Services.Email;
using Scriptorium_Nova.Web.Common.Filters;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Data.Seeding;
using Scriptorium_Nova.Web.Hubs;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;

const string adminRecoveryArgument = "--recover-admin-password";
bool recoverAdminPassword = args.Contains(adminRecoveryArgument, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != adminRecoveryArgument).ToArray());

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<DomainExceptionFilter>();
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddOpenApi();

builder.Services.AddRazorPages();
builder.Services.AddSignalR();
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IWorldConnectionCoordinator, WorldConnectionCoordinator>();
builder.Services.AddScoped<IHubSessionValidator, HubSessionValidator>();
builder.Services.AddSingleton<LiveEntryWatchService>();
builder.Services.AddSingleton<ILiveEntryWatchService>(services => services.GetRequiredService<LiveEntryWatchService>());
builder.Services.AddHostedService(services => services.GetRequiredService<LiveEntryWatchService>());

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;

        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager<SessionSignInManager>();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    // Locks and role changes made by an administrator apply within a minute.
    options.ValidationInterval = TimeSpan.FromMinutes(1);
    options.OnRefreshingPrincipal = UserSessionCookieEvents.PreserveSessionOnRefresh;
});

builder.Services.AddScoped<UserSessionStore>();
builder.Services.AddScoped<UserSessionCookieEvents>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.AccessDeniedPath = "/Home/AccessDenied";
    options.EventsType = typeof(UserSessionCookieEvents);
});

builder.Services.AddOptions<SmtpEmailOptions>().BindConfiguration("Email:Smtp")
    .Validate(options => options.IsValid(builder.Environment.IsDevelopment()),
        "Enabled SMTP requires a valid host, port, sender, paired credentials and HTTPS public base URL. Plain SMTP/HTTP is allowed only for local Development.")
    .ValidateOnStart();
builder.Services.AddScoped<IProfileEmailSender, SmtpProfileEmailSender>();
builder.Services.AddScoped<IProfileEmailService, ProfileEmailService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (rejected, cancellation) =>
    {
        rejected.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        rejected.HttpContext.Response.Headers["Retry-After"] = "600";
        return new ValueTask(rejected.HttpContext.Response.WriteAsync(
            "Too many requests. Wait briefly, then try again.", cancellation));
    };
    options.AddPolicy("public-read", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("email-change", http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IContentRenderer, ContentRenderer>();
builder.Services.AddScoped<IEntryLinkResolver, EntryLinkResolver>();
builder.Services.AddScoped<IContentRenderingService, ContentRenderingService>();
builder.Services.AddScoped<IContentPreviewService, ContentPreviewService>();
builder.Services.AddScoped<IEntryTypeService, EntryTypeService>();
builder.Services.AddScoped<IEntryService, EntryService>();
builder.Services.AddScoped<ICustomAttributeValueValidator, CustomAttributeValueValidator>();
builder.Services.AddScoped<ICustomAttributeService, CustomAttributeService>();
builder.Services.AddScoped<IEntryTrashService, EntryTrashService>();
builder.Services.AddScoped<IRelationshipService, RelationshipService>();
builder.Services.AddScoped<IWorldRelationshipTypeService, WorldRelationshipTypeService>();
builder.Services.AddScoped<INoteService, NoteService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IEntryMediaStorage, EntryMediaStorage>();
builder.Services.AddScoped<IEntryMediaService, EntryMediaService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IWorldAccessService, WorldAccessService>();
builder.Services.AddScoped<WorldService>();
builder.Services.AddScoped<IWorldService, CoordinatedWorldService>();
builder.Services.AddScoped<IWorldTrashService, WorldTrashService>();
builder.Services.AddScoped<IWorldNavigationService, WorldNavigationService>();
builder.Services.AddScoped<IWorldStructureService, WorldStructureService>();
builder.Services.AddScoped<IActiveWorldService, ActiveWorldService>();
builder.Services.AddScoped<IWorldMembershipService, WorldMembershipService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<IWorldEntryTypeService, WorldEntryTypeService>();
builder.Services.AddScoped<IWorldTagService, WorldTagService>();
builder.Services.AddScoped<IPublishingService, PublishingService>();
builder.Services.AddScoped<AdminWorldService>();
builder.Services.AddScoped<IAdminWorldService, CoordinatedAdminWorldService>();

var app = builder.Build();
app.Logger.LogInformation("Scriptorium Nova starting in {Environment}", app.Environment.EnvironmentName);

if (recoverAdminPassword)
{
    await using (app)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        await IdentitySeeder.RecoverAdminPasswordAsync(scope.ServiceProvider);
    }
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}");

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets();
app.MapOpenApi("/openapi/{documentName}.json");
app.MapHub<WorldCollaborationHub>("/hubs/world-collaboration");
app.MapHealthChecks("/health");

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

using (IServiceScope scope = app.Services.CreateScope())
{
    ApplicationDbContext context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await context.Database.MigrateAsync();

    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
    await RelationshipTypeSeeder.SeedAsync(scope.ServiceProvider);
    await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();