using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Content;

/// <summary>
/// LinkPreview section (CT-042). Public internet pages are always previewed. Addresses inside the company network are
/// previewed only for host names listed in <see cref="InternalHosts"/> ("wiki.tma.com.vn" or "*.tma.com.vn"), so the
/// server cannot be used to probe internal services (SSRF). Loopback and link-local addresses are never contacted.
/// </summary>
public sealed record LinkPreviewOptions
{
    public const string SectionName = "LinkPreview";

    public bool Enabled { get; init; } = true;

    public IReadOnlyList<string> InternalHosts { get; init; } = [];

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);

    public static LinkPreviewOptions From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var hosts = section.GetSection("InternalHosts").GetChildren().Select(c => c.Value)
            .Concat((section["InternalHostList"] ?? string.Empty).Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
            .Where(h => !string.IsNullOrWhiteSpace(h))
            .Select(h => h!.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        return new LinkPreviewOptions
        {
            Enabled = !string.Equals(section["Enabled"], "false", StringComparison.OrdinalIgnoreCase),
            InternalHosts = hosts,
        };
    }

    /// <summary>Exact host, or "*.example.com" for any host under example.com (not example.com itself).</summary>
    public bool AllowsInternal(string host)
    {
        var name = host.TrimEnd('.').ToLowerInvariant();
        return InternalHosts.Any(pattern => pattern.StartsWith("*.", StringComparison.Ordinal)
            ? name.EndsWith(pattern[1..], StringComparison.Ordinal) && name.Length > pattern.Length - 1
            : name == pattern);
    }
}
