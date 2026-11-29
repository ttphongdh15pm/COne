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

    /// <summary>Users mentioned in cleaned comment HTML (<c>&lt;span class="mention" data-user-id="…"&gt;</c>, FR-50), in order.</summary>
    IReadOnlyList<Guid> FindMentions(string html);

    /// <summary>
    /// Gives every mention the user's current name ("@Name"); mentions of users not in <paramref name="names"/> become plain
    /// text, so nobody can be mentioned outside the community and the shown name cannot be faked.
    /// </summary>
    string ApplyMentions(string html, IReadOnlyDictionary<Guid, string> names);
}
