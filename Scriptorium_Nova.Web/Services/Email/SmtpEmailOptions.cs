using System.Net.Mail;

namespace Scriptorium_Nova.Web.Services.Email;

public class SmtpEmailOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty;

    public bool IsValid(bool development)
    {
        if (!Enabled) return true;
        if (string.IsNullOrWhiteSpace(Host) || Port < 1 || Port > 65535 ||
            !MailAddress.TryCreate(FromAddress, out var from) || from.Address != FromAddress ||
            !Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out var url) ||
            !string.IsNullOrEmpty(url.UserInfo) || !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment))
        {
            return false;
        }
        bool localSmtp = Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || Host == "127.0.0.1" || Host == "::1";
        bool safeUrl = url.Scheme == Uri.UriSchemeHttps ||
            (development && url.IsLoopback && url.Scheme == Uri.UriSchemeHttp);
        bool pairedCredentials = string.IsNullOrEmpty(UserName) == string.IsNullOrEmpty(Password);
        return safeUrl && pairedCredentials && (EnableSsl || (development && localSmtp));
    }
}
