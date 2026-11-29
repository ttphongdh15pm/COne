namespace COne.Contracts.Content;

/// <summary>Rich text profiles: "Full" (announcements, events) or "Comment" (ADR-0006).</summary>
public static class RichTextProfiles
{
    public const string Full = "Full";
    public const string Comment = "Comment";
}

/// <summary>HTML pasted into the editor, to be cleaned the same way the server cleans what it stores.</summary>
public sealed record CleanHtmlRequest(string Html, string Profile);

public sealed record CleanHtmlResponse(string Html);
