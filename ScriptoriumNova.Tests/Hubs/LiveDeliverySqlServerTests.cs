using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Hubs;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using ScriptoriumNova.Tests.Data;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Hubs;

public sealed class LiveDeliverySqlServerTests
{
    [LocalDbTheory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Category", "SqlServer")]
    public async Task RevocationCannotCommitBetweenAuthorizationAndDelivery(bool logout)
    {
        string name = $"ScriptoriumNova_LiveTest_{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(
            $"Server=(localdb)\\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True;"));
        services.AddDefaultIdentity<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<UserSessionStore>();
        services.AddScoped<IHubSessionValidator, HubSessionValidator>();
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await context.Database.EnsureCreatedAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { Id = "owner", UserName = "owner", DisplayName = "Owner" };
            Assert.True((await users.CreateAsync(user)).Succeeded);
            World world = TestData.AddWorld(context, user.Id);
            Entry entry = TestData.AddEntry(context, world.Id, user.Id);
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(users.Options.ClaimsIdentity.UserIdClaimType, user.Id),
                new Claim(users.Options.ClaimsIdentity.SecurityStampClaimType, user.SecurityStamp!)
            ], "test"));
            var sessions = scope.ServiceProvider.GetRequiredService<UserSessionStore>();
            await sessions.CreateAsync(principal);
            var caller = Substitute.For<HubCallerContext>();
            caller.ConnectionId.Returns("connection");
            caller.User.Returns(principal);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var client = Substitute.For<ISingleClientProxy>();
            client.SendCoreAsync("EntryChanged", Arg.Any<object?[]>(), Arg.Any<CancellationToken>())
                .Returns(_ => { entered.TrySetResult(); return release.Task; });
            var clients = Substitute.For<IHubClients>();
            clients.Client("connection").Returns(client);
            var hub = Substitute.For<IHubContext<WorldCollaborationHub>>();
            hub.Clients.Returns(clients);
            var watch = new LiveEntryWatchService(provider.GetRequiredService<IServiceScopeFactory>(), hub,
                Substitute.For<IWorldConnectionCoordinator>(), NullLogger<LiveEntryWatchService>.Instance);
            Assert.True(await watch.WatchAsync(caller, user.Id, world.Id, entry.Id, DateTimeOffset.UtcNow.AddHours(1)));
            entry.Summary = "Changed";
            await context.SaveChangesAsync();
            Task delivery = watch.RefreshOnceAsync();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await using AsyncServiceScope removalScope = provider.CreateAsyncScope();
            var removalContext = removalScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Task revocation = logout ? sessions.RevokeAsync(principal) : removalContext.WorldMembers
                .Where(member => member.WorldId == world.Id && member.UserId == user.Id).ExecuteDeleteAsync();
            Assert.NotSame(revocation, await Task.WhenAny(revocation, Task.Delay(500)));
            release.TrySetResult();
            await Task.WhenAll(delivery, revocation).WaitAsync(TimeSpan.FromSeconds(10));
            await watch.RefreshOnceAsync();
            caller.Received(1).Abort();
            await client.Received(1).SendCoreAsync("EntryChanged", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            release.TrySetResult();
            await context.Database.EnsureDeletedAsync();
        }
    }
}
