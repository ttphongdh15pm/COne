using COne.Application.Notifications;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace COne.Infrastructure.Email;

/// <summary>Sends email over SMTP with MailKit (CT-080). One connection per email: digests keep the volume low.</summary>
public sealed class SmtpEmailSender(EmailOptions options) : IEmailSender
{
    public bool IsEnabled => options.IsEnabled;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var host = options.Host;
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("Email is not configured (Email:Host).");
        }

        using var mime = ToMime(message);
        using var client = new SmtpClient();
        await client.ConnectAsync(host, options.Port, Security(options.Security), cancellationToken);
        if (!string.IsNullOrEmpty(options.Username))
        {
            await client.AuthenticateAsync(options.Username, options.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    public MimeMessage ToMime(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(options.FromName, options.FromAddress));
        mime.To.Add(new MailboxAddress(message.ToName, message.To));
        mime.Subject = message.Subject;
        if (message.UnsubscribeUrl is { } unsubscribe)
        {
            // RFC 2369; mail clients show their own unsubscribe button.
            mime.Headers.Add("List-Unsubscribe", $"<{unsubscribe.AbsoluteUri}>");
        }

        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();
        return mime;
    }

    private static SecureSocketOptions Security(string value) => value.ToUpperInvariant() switch
    {
        "NONE" => SecureSocketOptions.None,
        "STARTTLS" => SecureSocketOptions.StartTls,
        "SSLONCONNECT" => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.Auto,
    };
}
