using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Email;

/// <summary>
/// Email section (CT-080): the internal SMTP server (ADR-0001, no mail SaaS). Without a host, email is off and
/// notifications stay in the app. The password comes only from a Docker/Podman secret file (Email:PasswordFile).
/// A class, not a record: a generated ToString would print the password.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string? Host { get; init; }

    public int Port { get; init; } = 25;

    /// <summary>Auto (STARTTLS when offered), None, StartTls or SslOnConnect.</summary>
    public string Security { get; init; } = "Auto";

    public string? Username { get; init; }

    public string? Password { get; init; }

    public string FromAddress { get; init; } = "cone@localhost";

    public string FromName { get; init; } = "COne";

    /// <summary>The public address of the web app, for the links in emails.</summary>
    public Uri SiteUrl { get; init; } = new("https://localhost:8443");

    public bool IsEnabled => !string.IsNullOrWhiteSpace(Host);

    public static EmailOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var passwordFile = section["PasswordFile"];
        string? password = null;
        if (!string.IsNullOrWhiteSpace(passwordFile))
        {
            password = File.Exists(passwordFile)
                ? File.ReadAllText(passwordFile).Trim()
                : throw new InvalidOperationException($"Email:PasswordFile {passwordFile} does not exist.");
        }
        return new EmailOptions
        {
            Host = section["Host"],
            Port = int.TryParse(section["Port"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : 25,
            Security = section["Security"] ?? "Auto",
            Username = section["Username"],
            Password = password,
            FromAddress = section["FromAddress"] ?? "cone@localhost",
            FromName = section["FromName"] ?? "COne",
            SiteUrl = Uri.TryCreate(section["SiteUrl"], UriKind.Absolute, out var site) ? site : new Uri("https://localhost:8443"),
        };
    }
}
