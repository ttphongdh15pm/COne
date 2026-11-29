namespace COne.Contracts.Content;

/// <summary>Links found in a comment (CT-042); at most <see cref="MaxUrls"/> per request.</summary>
public sealed record LinkPreviewRequest(IReadOnlyList<string> Urls)
{
    public const int MaxUrls = 5;
}

/// <summary><see cref="Title"/> is null when the page could not or may not be read; the link is still shown.</summary>
public sealed record LinkPreviewResponse(string Url, string Host, string? Title);
