using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Storage;

/// <summary>
/// Storage section (CT-005). ServiceUrl is how the server reaches S3 (inside the container network);
/// PublicUrl is the address browsers use for pre-signed URLs (through the Caddy proxy, same origin as the web app).
/// </summary>
public sealed record StorageOptions
{
    public const string SectionName = "Storage";

    public required Uri ServiceUrl { get; init; }

    public required Uri PublicUrl { get; init; }

    public required string AccessKey { get; init; }

    public required string SecretKey { get; init; }

    public string Region { get; init; } = "us-east-1";

    public string UploadsBucket { get; init; } = "cone-uploads";

    public string PreviewsBucket { get; init; } = "cone-previews";

    public string QuarantineBucket { get; init; } = "cone-quarantine";

    /// <summary>
    /// Reads Storage:*. Keys come from Storage:AccessKey/SecretKey or, in containers, from the SeaweedFS identity file
    /// named by Storage:CredentialsFile (the first identity's first credential), so they never sit in environment variables.
    /// Returns null when storage is not configured.
    /// </summary>
    public static StorageOptions? From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var serviceUrlText = section["ServiceUrl"];
        var publicUrlText = section["PublicUrl"];
        if (string.IsNullOrWhiteSpace(serviceUrlText))
        {
            return null;
        }

        var accessKey = section["AccessKey"];
        var secretKey = section["SecretKey"];
        var credentialsFile = section["CredentialsFile"];
        if (!string.IsNullOrWhiteSpace(credentialsFile) && File.Exists(credentialsFile))
        {
            (accessKey, secretKey) = ReadSeaweedCredentials(File.ReadAllText(credentialsFile));
        }

        var serviceUrl = new Uri(serviceUrlText, UriKind.Absolute);
        return new StorageOptions
        {
            ServiceUrl = serviceUrl,
            PublicUrl = string.IsNullOrWhiteSpace(publicUrlText) ? serviceUrl : new Uri(publicUrlText, UriKind.Absolute),
            AccessKey = accessKey ?? throw new InvalidOperationException("Missing Storage:AccessKey or Storage:CredentialsFile."),
            SecretKey = secretKey ?? throw new InvalidOperationException("Missing Storage:SecretKey or Storage:CredentialsFile."),
            Region = section["Region"] ?? "us-east-1",
            UploadsBucket = section["UploadsBucket"] ?? "cone-uploads",
            PreviewsBucket = section["PreviewsBucket"] ?? "cone-previews",
            QuarantineBucket = section["QuarantineBucket"] ?? "cone-quarantine",
        };
    }

    internal static (string AccessKey, string SecretKey) ReadSeaweedCredentials(string json)
    {
        using var document = JsonDocument.Parse(json);
        var credential = document.RootElement.GetProperty("identities")[0].GetProperty("credentials")[0];
        return (credential.GetProperty("accessKey").GetString() ?? string.Empty, credential.GetProperty("secretKey").GetString() ?? string.Empty);
    }
}
