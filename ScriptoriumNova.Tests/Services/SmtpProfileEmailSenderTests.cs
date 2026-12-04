using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Options;
using Scriptorium_Nova.Web.Services.Email;

namespace ScriptoriumNova.Tests.Services;

public class SmtpProfileEmailSenderTests
{
    private static SmtpEmailOptions Local() => new()
    {
        Enabled = true, Host = "localhost", Port = 1025, EnableSsl = false,
        FromAddress = "noreply@scriptorium.local", PublicBaseUrl = "http://localhost:5000"
    };

    [Fact]
    public void Configuration_DisabledIsValidWithoutSettings()
    {
        Assert.True(new SmtpEmailOptions().IsValid(false));
        Assert.False(new SmtpEmailOptions { Enabled = true }.IsValid(true));
    }

    [Fact]
    public void Configuration_PlainDeliveryOnlyAllowedLocallyInDevelopment()
    {
        var options = Local();
        Assert.True(options.IsValid(true));
        Assert.False(options.IsValid(false));
        options.Host = "smtp.example.com";
        Assert.False(options.IsValid(true));
        options.EnableSsl = true;
        options.PublicBaseUrl = "https://example.com";
        Assert.True(options.IsValid(false));
        options.UserName = "user";
        Assert.False(options.IsValid(false));
        options.Password = "secret";
        Assert.True(options.IsValid(false));
    }

    [Theory]
    [InlineData("https://example.com/?token=bad")]
    [InlineData("https://user:pass@example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://example.com")]
    public void Configuration_RejectsUnsafePublicUrls(string url)
    {
        var options = Local();
        options.PublicBaseUrl = url;
        Assert.False(options.IsValid(true));
    }

    [Fact]
    public async Task DisabledSender_ExplicitlyRejectsDelivery()
    {
        var sender = new SmtpProfileEmailSender(Options.Create(new SmtpEmailOptions()));
        Assert.False(sender.IsConfigured);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendEmailChangeAsync("new@test.local", "token"));
    }

    [Fact]
    public async Task LocalSmtp_DeliversMessageWithConfiguredConfirmationUrl()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task<string> inbox = ReceiveAsync(listener, timeout.Token);
        var options = Local();
        options.Host = "127.0.0.1";
        options.Port = port;
        var sender = new SmtpProfileEmailSender(Options.Create(options));
        await sender.SendEmailChangeAsync("new@test.local", "bound-token");
        string message = await inbox;
        Assert.Contains("To: new@test.local", message);
        Assert.Contains("Confirm your Scriptorium Nova email change", message);
        string body = message.Substring(message.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4);
        string decoded;
        if (message.Contains("Content-Transfer-Encoding: base64", StringComparison.OrdinalIgnoreCase))
        {
            decoded = Encoding.UTF8.GetString(Convert.FromBase64String(body));
        }
        else
        {
            decoded = System.Text.RegularExpressions.Regex.Replace(body, @"=\r?\n", string.Empty);
            decoded = System.Text.RegularExpressions.Regex.Replace(decoded, "=([0-9A-Fa-f]{2})",
                match => ((char)Convert.ToByte(match.Groups[1].Value, 16)).ToString());
        }
        Assert.Contains("http://localhost:5000/Profile/Email/Confirm?email=new@test.local&code=Ym91bmQtdG9rZW4", decoded);
        Assert.DoesNotContain("bound-token", decoded);
    }

    private static async Task<string> ReceiveAsync(TcpListener listener, CancellationToken cancellation)
    {
        using TcpClient client = await listener.AcceptTcpClientAsync(cancellation);
        using NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 localhost test SMTP");
        var body = new StringBuilder();
        bool data = false;
        while (await reader.ReadLineAsync(cancellation) is string line)
        {
            if (data)
            {
                if (line == ".")
                {
                    await writer.WriteLineAsync("250 accepted");
                    return body.ToString();
                }
                body.AppendLine(line);
            }
            else if (line.StartsWith("DATA", StringComparison.Ordinal))
            {
                data = true;
                await writer.WriteLineAsync("354 send message");
            }
            else
            {
                await writer.WriteLineAsync("250 OK");
            }
        }
        throw new InvalidOperationException("SMTP client disconnected before delivering a message.");
    }
}
