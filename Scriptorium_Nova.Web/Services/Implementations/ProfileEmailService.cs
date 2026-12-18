using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Scriptorium_Nova.Web.Common;
using Scriptorium_Nova.Web.Common.Exceptions;
using Scriptorium_Nova.Web.Data;
using Scriptorium_Nova.Web.Data.Models;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Implementations;

public class ProfileEmailService : IProfileEmailService
{
    private readonly ApplicationDbContext context;
    private readonly UserManager<ApplicationUser> users;
    private readonly ICurrentUserService currentUser;
    private readonly IProfileEmailSender sender;
    private readonly ILogger<ProfileEmailService> logger;

    public ProfileEmailService(ApplicationDbContext context, UserManager<ApplicationUser> users,
        ICurrentUserService currentUser, IProfileEmailSender sender, ILogger<ProfileEmailService> logger)
    {
        this.context = context;
        this.users = users;
        this.currentUser = currentUser;
        this.sender = sender;
        this.logger = logger;
    }

    public bool IsAvailable => sender.IsConfigured;

    public async Task<ServiceResult> RequestChangeAsync(string newEmail, string currentPassword)
    {
        ApplicationUser user = await RequireUserAsync();
        if (!IsAvailable) return ServiceResult.Failure("Email changes are unavailable until email delivery is configured.");
        string email = newEmail.Trim();
        if (!ValidEmail(email)) return ServiceResult.Failure("Enter a valid email address of at most 256 characters.");
        if (string.IsNullOrEmpty(currentPassword) || !await users.CheckPasswordAsync(user, currentPassword))
        {
            return ServiceResult.Failure("The current password is incorrect.");
        }
        ServiceResult available = await CheckEmailAsync(user, email);
        if (!available.Succeeded) return available;
        string token = await users.GenerateChangeEmailTokenAsync(user, email);
        try
        {
            await sender.SendEmailChangeAsync(email, token);
        }
        catch (SmtpException exception)
        {
            // Do not log the message body or token, including SMTP exception text.
            logger.LogError("Email-change delivery failed with SMTP status {Status}.", exception.StatusCode);
            return ServiceResult.Failure("The confirmation email could not be sent. Try again later; your login email is unchanged.");
        }
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ConfirmChangeAsync(string email, string code)
    {
        ApplicationUser user = await RequireUserAsync();
        if (!IsAvailable) return ServiceResult.Failure("Email changes are unavailable until email delivery is configured.");
        if (!ValidEmail(email) || string.IsNullOrEmpty(code) || code.Length > 4096)
        {
            return ServiceResult.Failure("The confirmation link is invalid or expired. Request a new link.");
        }
        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return ServiceResult.Failure("The confirmation link is invalid or expired. Request a new link.");
        }

        ServiceResult available = await CheckEmailAsync(user, email);
        if (!available.Succeeded) return available;
        await using var transaction = await context.Database.BeginTransactionAsync();
        IdentityResult result = await users.ChangeEmailAsync(user, email, token);
        if (result.Succeeded) result = await users.SetUserNameAsync(user, email);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            await context.Entry(user).ReloadAsync();
            return ServiceResult.Failure(string.Join("; ", result.Errors.Select(error => error.Description)));
        }
        context.ActivityLogEntries.Add(new ActivityLogEntry
        {
            ActorId = user.Id,
            SubjectUserId = user.Id,
            Action = "account.email_changed"
        });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return ServiceResult.Success();
    }

    private async Task<ServiceResult> CheckEmailAsync(ApplicationUser user, string email)
    {
        if (users.NormalizeEmail(user.Email) == users.NormalizeEmail(email))
            return ServiceResult.Failure("Choose a different email address.");
        ApplicationUser? emailOwner = await users.FindByEmailAsync(email);
        ApplicationUser? loginOwner = await users.FindByNameAsync(email);
        if ((emailOwner != null && emailOwner.Id != user.Id) || (loginOwner != null && loginOwner.Id != user.Id))
            return ServiceResult.Failure("That email address is unavailable.");
        return ServiceResult.Success();
    }

    private static bool ValidEmail(string email) => email.Length <= 256 &&
        new EmailAddressAttribute().IsValid(email) && MailAddress.TryCreate(email, out var address) && address.Address == email;

    private async Task<ApplicationUser> RequireUserAsync() =>
        await users.FindByIdAsync(currentUser.GetRequiredUserId())
        ?? throw new NotFoundException("Your account was not found.");
}
