using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Implementations;
using Scriptorium_Nova.Web.Services.Interfaces;
using ScriptoriumNova.Tests.Infrastructure;

namespace ScriptoriumNova.Tests.Services;

public sealed class ProfileEmailServiceTests : IDisposable
{
    private const string Password = "Test-Passw0rd!";
    private const string NewEmail = "new@test.local";
    private readonly TestIdentityHost host = new();
    private readonly IProfileEmailSender sender = Substitute.For<IProfileEmailSender>();

    public ProfileEmailServiceTests() => sender.IsConfigured.Returns(true);
    public void Dispose() => host.Dispose();
    private ProfileEmailService Service(IServiceScope scope, string id = "me") => new(
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), Users(scope), TestData.CurrentUser(id), sender,
        scope.ServiceProvider.GetRequiredService<ILogger<ProfileEmailService>>());
    private static UserManager<ApplicationUser> Users(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    private async Task<ApplicationUser> AddMe(IServiceScope scope)
    {
        ApplicationUser user = await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "me", RoleNames.User);
        Assert.True((await Users(scope).AddPasswordAsync(user, Password)).Succeeded);
        return user;
    }
    private static string Code(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    [Fact]
    public async Task Request_SendsBoundTokenWithoutChangingAccountThenConfirmationUpdatesLogin()
    {
        string? token = null;
        string stamp;
        using (IServiceScope scope = host.CreateScope())
        {
            ApplicationUser user = await AddMe(scope);
            stamp = user.SecurityStamp!;
            await sender.SendEmailChangeAsync(NewEmail, Arg.Do<string>(value => token = value));
            Assert.True((await Service(scope).RequestChangeAsync("  " + NewEmail + "  ", Password)).Succeeded);
            Assert.Equal("me@test.local", user.Email);
            Assert.Equal("me@test.local", user.UserName);
            Assert.False(user.EmailConfirmed);
            Assert.Equal(stamp, user.SecurityStamp);
        }
        using (IServiceScope confirm = host.CreateScope())
        {
            Assert.NotNull(token);
            Assert.True((await Service(confirm).ConfirmChangeAsync(NewEmail, Code(token))).Succeeded);
        }
        using IServiceScope verify = host.CreateScope();
        ApplicationUser saved = (await Users(verify).FindByIdAsync("me"))!;
        Assert.Equal(NewEmail, saved.Email);
        Assert.Equal(NewEmail, saved.UserName);
        Assert.True(saved.EmailConfirmed);
        Assert.NotEqual(stamp, saved.SecurityStamp);
        Assert.True(await Users(verify).CheckPasswordAsync(saved, Password));
        Assert.Null(await Users(verify).FindByNameAsync("me@test.local"));
        Assert.Equal("me", (await Users(verify).FindByNameAsync(NewEmail))!.Id);
        Assert.Equal(new[] { RoleNames.User }, await Users(verify).GetRolesAsync(saved));
        Assert.False((await Service(verify).ConfirmChangeAsync(NewEmail, Code(token!))).Succeeded);
        ActivityLogEntry log = Assert.Single(await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>().ActivityLogEntries.ToListAsync());
        Assert.Equal(("account.email_changed", "me", "me"), (log.Action, log.ActorId, log.SubjectUserId));
        Assert.Null(log.Detail);
    }

    [Fact]
    public async Task Confirmation_AuditFailureRollsBackEmailLoginAndSecurityStamp()
    {
        string stamp;
        using (IServiceScope scope = host.CreateScope())
        {
            ApplicationUser user = await AddMe(scope);
            stamp = user.SecurityStamp!;
            string code = Code(await Users(scope).GenerateChangeEmailTokenAsync(user, NewEmail));
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_profile_audit BEFORE INSERT ON ActivityLogEntries BEGIN SELECT RAISE(ABORT, 'audit rejected'); END;");
            await Assert.ThrowsAsync<DbUpdateException>(() => Service(scope).ConfirmChangeAsync(NewEmail, code));
        }
        using IServiceScope verify = host.CreateScope();
        ApplicationUser saved = (await Users(verify).FindByIdAsync("me"))!;
        Assert.Equal("me@test.local", saved.Email);
        Assert.Equal("me@test.local", saved.UserName);
        Assert.False(saved.EmailConfirmed);
        Assert.Equal(stamp, saved.SecurityStamp);
        Assert.True(await Users(verify).CheckPasswordAsync(saved, Password));
        Assert.Empty(await verify.ServiceProvider.GetRequiredService<ApplicationDbContext>().ActivityLogEntries.ToListAsync());
    }

    [Theory]
    [InlineData("wrong", "new@test.local")]
    [InlineData(Password, "not-an-email")]
    [InlineData(Password, "ME@test.local")]
    [InlineData(Password, "other@test.local")]
    public async Task Request_InvalidPasswordAddressOrDuplicateDoesNotSend(string password, string email)
    {
        using IServiceScope scope = host.CreateScope();
        await AddMe(scope);
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "other", RoleNames.User);
        Assert.False((await Service(scope).RequestChangeAsync(email, password)).Succeeded);
        await sender.DidNotReceive().SendEmailChangeAsync(Arg.Any<string>(), Arg.Any<string>());
        Assert.Equal("me@test.local", (await Users(scope).FindByIdAsync("me"))!.Email);
    }

    [Fact]
    public async Task DisabledDelivery_RejectsRequestAndConfirmation()
    {
        using IServiceScope scope = host.CreateScope();
        await AddMe(scope);
        sender.IsConfigured.Returns(false);
        Assert.False(Service(scope).IsAvailable);
        Assert.False((await Service(scope).RequestChangeAsync(NewEmail, Password)).Succeeded);
        Assert.False((await Service(scope).ConfirmChangeAsync(NewEmail, "code")).Succeeded);
        await sender.DidNotReceive().SendEmailChangeAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task SmtpFailure_IsReportedWithoutChangingLogin()
    {
        using IServiceScope scope = host.CreateScope();
        await AddMe(scope);
        sender.SendEmailChangeAsync(Arg.Any<string>(), Arg.Any<string>()).Returns<Task>(_ => throw new SmtpException("Delivery rejected"));
        var result = await Service(scope).RequestChangeAsync(NewEmail, Password);
        Assert.False(result.Succeeded);
        Assert.Contains("could not be sent", result.Error);
        Assert.Equal("me@test.local", (await Users(scope).FindByIdAsync("me"))!.Email);
    }

    [Theory]
    [InlineData("wrong-user")]
    [InlineData("wrong-email")]
    [InlineData("malformed")]
    [InlineData("tampered")]
    [InlineData("password-changed")]
    public async Task Confirmation_RejectsUnboundOrInvalidTokens(string kind)
    {
        using IServiceScope scope = host.CreateScope();
        ApplicationUser me = await AddMe(scope);
        await TestIdentityHost.AddUserAsync(scope.ServiceProvider, "other", RoleNames.User);
        string code = Code(await Users(scope).GenerateChangeEmailTokenAsync(me, NewEmail));
        string email = NewEmail;
        string id = "me";
        if (kind == "wrong-user") id = "other";
        if (kind == "wrong-email") email = "different@test.local";
        if (kind == "malformed") code = "!not-base64!";
        if (kind == "tampered") code = Code("fake-token");
        if (kind == "password-changed") Assert.True((await Users(scope).ChangePasswordAsync(me, Password, "Changed-Passw0rd!")).Succeeded);
        Assert.False((await Service(scope, id).ConfirmChangeAsync(email, code)).Succeeded);
        Assert.Equal("me@test.local", (await Users(scope).FindByIdAsync("me"))!.Email);
        Assert.Equal("other@test.local", (await Users(scope).FindByIdAsync("other"))!.Email);
    }

    [Fact]
    public async Task Confirmation_ExpiredTokenIsRejected()
    {
        using var expiredHost = new TestIdentityHost(services => services.Configure<DataProtectionTokenProviderOptions>(
            options => options.TokenLifespan = TimeSpan.FromSeconds(-1)));
        using IServiceScope scope = expiredHost.CreateScope();
        ApplicationUser user = await AddMe(scope);
        string code = Code(await Users(scope).GenerateChangeEmailTokenAsync(user, NewEmail));
        Assert.False((await Service(scope).ConfirmChangeAsync(NewEmail, code)).Succeeded);
    }

    [Fact]
    public async Task Confirmation_RechecksEmailAvailabilityAfterRequest()
    {
        using IServiceScope scope = host.CreateScope();
        ApplicationUser user = await AddMe(scope);
        string code = Code(await Users(scope).GenerateChangeEmailTokenAsync(user, NewEmail));
        var other = new ApplicationUser { UserName = NewEmail, Email = NewEmail, DisplayName = "Other" };
        Assert.True((await Users(scope).CreateAsync(other)).Succeeded);
        Assert.False((await Service(scope).ConfirmChangeAsync(NewEmail, code)).Succeeded);
        Assert.Equal("me@test.local", user.Email);
    }

    [Fact]
    public async Task Confirmation_LoginUpdateFailureRollsBackEmailVerificationAndStamp()
    {
        using var rollbackHost = new TestIdentityHost(services => services.AddScoped<IUserValidator<ApplicationUser>, RejectNewLoginValidator>());
        string stamp;
        using (IServiceScope scope = rollbackHost.CreateScope())
        {
            ApplicationUser user = await AddMe(scope);
            stamp = user.SecurityStamp!;
            string code = Code(await Users(scope).GenerateChangeEmailTokenAsync(user, NewEmail));
            var result = await Service(scope).ConfirmChangeAsync(NewEmail, code);
            Assert.False(result.Succeeded);
            Assert.Equal("me@test.local", user.Email);
            Assert.Equal("me@test.local", user.UserName);
        }
        using IServiceScope verify = rollbackHost.CreateScope();
        ApplicationUser saved = (await Users(verify).FindByIdAsync("me"))!;
        Assert.False(saved.EmailConfirmed);
        Assert.Equal(stamp, saved.SecurityStamp);
        Assert.Equal("me@test.local", saved.Email);
    }

    private sealed class RejectNewLoginValidator : IUserValidator<ApplicationUser>
    {
        public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user) =>
            Task.FromResult(user.UserName == NewEmail
                ? IdentityResult.Failed(new IdentityError { Description = "Login update rejected" }) : IdentityResult.Success);
    }

    [Fact]
    public async Task MissingAccount_IsRejectedBeforeSendingOrConfirming()
    {
        using IServiceScope scope = host.CreateScope();
        await Assert.ThrowsAsync<NotFoundException>(() => Service(scope).RequestChangeAsync(NewEmail, Password));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(scope).ConfirmChangeAsync(NewEmail, "code"));
    }
}
