namespace COne.Contracts.Posts;

/// <summary>
/// HTML from the comment editor; the server cleans it (ADR-0006) and checks mentions
/// (<c>&lt;span class="mention" data-user-id="…"&gt;</c>). <see cref="ParentId"/> answers a comment (one level, FR-50).
/// </summary>
public sealed record CreateCommentRequest(string BodyHtml, Guid? ParentId = null);

public sealed record UpdateCommentRequest(string BodyHtml);

public sealed record SetCommentsEnabledRequest(bool Enabled);

/// <summary>A deleted comment that still has replies has <see cref="IsDeleted"/> set and an empty body.</summary>
public sealed record CommentResponse(
    Guid Id,
    Guid PostId,
    Guid? ParentId,
    Guid AuthorId,
    string AuthorName,
    string BodyHtml,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    bool IsDeleted,
    bool CanEdit,
    bool CanDelete,
    IReadOnlyList<CommentResponse> Replies,
    IReadOnlyList<ReactionResponse>? Reactions = null,
    bool IsHidden = false,
    bool CanReport = false,
    bool CanUnhide = false);

/// <param name="CommentsEnabled">False when the author turned comments off.</param>
/// <param name="CanComment">The user may write a comment now.</param>
/// <param name="CanToggle">The user may turn comments on or off.</param>
/// <param name="CanReact">The user may react to the comments (CT-071).</param>
public sealed record CommentListResponse(
    Guid PostId, bool CommentsEnabled, bool CanComment, bool CanToggle, int Count, IReadOnlyList<CommentResponse> Comments, bool CanReact = false);
