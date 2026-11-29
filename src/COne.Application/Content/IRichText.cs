namespace COne.Application.Content;

/// <summary>Which formatting a field allows (ADR-0006, TS-8).</summary>
public enum RichTextProfile
{
    /// <summary>Announcements and event descriptions: the whole FR-25 toolbox.</summary>
    Full = 0,

    /// <summary>Comments: bold, italic, link, inline code.</summary>
    Comment = 1,
}

/// <summary>
/// Rich text is stored as whitelisted HTML (ADR-0006). Every write goes through <see cref="Sanitize"/>;
/// what is stored is safe to render as is in the web app and in email.
/// </summary>
public interface IRichText
{
    /// <summary>Keeps only the tags, attributes and styles of the profile; removes scripts, event handlers and foreign styles.</summary>
    string Sanitize(string? html, RichTextProfile profile);

    /// <summary>Text without markup, blocks separated by new lines (search, previews, plain-text email).</summary>
    string ToPlainText(string? html);
}
