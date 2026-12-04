using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Scriptorium_Nova.Web.Services.Interfaces;

namespace Scriptorium_Nova.Web.Services.Email;

public class SmtpProfileEmailSender : IProfileEmailSender
{
    private readonly SmtpEmailOptions options;

    public SmtpProfileEmailSender(IOptions<SmtpEmailOptions> options)
    {
        this.options = options.Value;
    }

    public bool IsConfigured => options.Enabled;

    public async Task SendEmailChangeAsync(string email, string token)
    {
        if (!IsConfigured) throw new InvalidOperationException("Email delivery is not configured.");
        string code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        string baseUrl = options.PublicBaseUrl.TrimEnd('/') + "/Profile/Email/Confirm";
        string link = QueryHelpers.AddQueryString(baseUrl, new Dictionary<string, string?> { ["email"] = email, ["code"] = code });
        using var message = new MailMessage(options.FromAddress, email)
        {
            Subject = "Confirm your Scriptorium Nova email change",
            Body = $"Sign in to the account that requested this change, then open the link and confirm your new login email:\n\n{link}\n\nThis link expires after one day. If you did not request this change, ignore this email.",
            BodyEncoding = Encoding.UTF8
        };
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };
        if (!string.IsNullOrEmpty(options.UserName))
        {
            client.Credentials = new NetworkCredential(options.UserName, options.Password);
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await client.SendMailAsync(message, timeout.Token);
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new SmtpException("SMTP delivery timed out.", exception);
        }
    }
}
