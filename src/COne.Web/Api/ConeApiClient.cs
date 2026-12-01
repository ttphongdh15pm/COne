using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Content;
using COne.Contracts.Files;
using COne.Contracts.Moderation;
using COne.Contracts.Notifications;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Web.Authentication;
using Microsoft.AspNetCore.Components.Authorization;

namespace COne.Web.Api;

/// <summary>Typed client for COne.Api. Every call carries the signed-in user's access token.</summary>
public interface IConeApiClient
{
    Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CommunityResponse>> ListCommunitiesAsync(CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> GetCommunityAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>409 Conflict means the user reached the community limit.</summary>
    Task<ApiResult<CommunityResponse>> CreateCommunityAsync(CreateCommunityRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> UpdateCommunityAsync(Guid communityId, UpdateCommunityRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> SetCommunityArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> JoinCommunityAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>Empty when the user may not read the community's channels.</summary>
    Task<IReadOnlyList<ChannelResponse>> ListChannelsAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>409 Conflict means the name is taken.</summary>
    Task<ApiResult<ChannelResponse>> CreateChannelAsync(Guid communityId, CreateChannelRequest request, CancellationToken cancellationToken);

    Task<ApiResult<ChannelResponse>> UpdateChannelAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, CancellationToken cancellationToken);

    Task<ApiResult<ChannelResponse>> SetChannelArchivedAsync(Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken);

    Task<ApiResult<List<ChannelResponse>>> ReorderChannelsAsync(Guid communityId, ReorderChannelsRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<MyInvitationResponse>> ListMyInvitationsAsync(CancellationToken cancellationToken);

    Task<HttpStatusCode> RespondToInvitationAsync(Guid invitationId, bool accept, CancellationToken cancellationToken);

    Task<HttpStatusCode> RequestToJoinAsync(Guid communityId, string? message, CancellationToken cancellationToken);

    Task<ApiResult<PagedResponse<MemberResponse>>> ListMembersAsync(
        Guid communityId, string? search, int page, int pageSize, CancellationToken cancellationToken);

    Task<HttpStatusCode> ChangeRoleAsync(Guid communityId, Guid userId, ChangeRoleRequest request, CancellationToken cancellationToken);

    Task<HttpStatusCode> RemoveMemberAsync(Guid communityId, Guid userId, CancellationToken cancellationToken);

    Task<HttpStatusCode> LeaveCommunityAsync(Guid communityId, CancellationToken cancellationToken);

    Task<ApiResult<InviteMembersResponse>> InviteMembersAsync(Guid communityId, InviteMembersRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<InvitationResponse>> ListInvitationsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<HttpStatusCode> CancelInvitationAsync(Guid communityId, Guid invitationId, CancellationToken cancellationToken);

    Task<IReadOnlyList<JoinRequestResponse>> ListJoinRequestsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<HttpStatusCode> DecideJoinRequestAsync(Guid communityId, Guid requestId, bool approve, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserSummaryResponse>> SearchUsersAsync(string search, CancellationToken cancellationToken);

    /// <summary>413 means too large, 415 not an accepted image type.</summary>
    Task<ApiResult<UploadTicketResponse>> StartCoverUploadAsync(Guid communityId, StartUploadRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> CompleteCoverUploadAsync(Guid communityId, CompleteUploadRequest request, CancellationToken cancellationToken);

    Task<HttpStatusCode> AbortCoverUploadAsync(Guid communityId, AbortUploadRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> RemoveCoverAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>Cleans pasted HTML with the server's whitelist; null when the Api refuses it.</summary>
    Task<string?> CleanHtmlAsync(string html, string profile, CancellationToken cancellationToken);

    /// <summary>Comments of a published post (CT-070); 404 when the post is not visible.</summary>
    Task<ApiResult<CommentListResponse>> ListCommentsAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>Returns the whole list again. 409 when comments are turned off, 400 when the text is empty.</summary>
    Task<ApiResult<CommentListResponse>> CreateCommentAsync(Guid communityId, Guid postId, CreateCommentRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommentListResponse>> UpdateCommentAsync(
        Guid communityId, Guid postId, Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken);

    Task<HttpStatusCode> DeleteCommentAsync(Guid communityId, Guid postId, Guid commentId, CancellationToken cancellationToken);

    Task<ApiResult<CommentListResponse>> SetCommentsEnabledAsync(Guid communityId, Guid postId, bool enabled, CancellationToken cancellationToken);

    /// <summary>Saves or un-saves a published post for the current user (CT-072).</summary>
    Task<HttpStatusCode> SetPostSavedAsync(Guid communityId, Guid postId, bool saved, CancellationToken cancellationToken);

    /// <summary>The current user's saved items, newest first. <paramref name="type"/> null = every type.</summary>
    Task<ApiResult<PagedResponse<SavedItemResponse>>> ListBookmarksAsync(string? type, string? search, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>The email types the current user can stop, and whether they still get them (CT-080).</summary>
    Task<ApiResult<List<EmailSubscriptionResponse>>> ListEmailSubscriptionsAsync(CancellationToken cancellationToken);

    /// <summary>CT-100: reports a post, or a comment when <paramref name="commentId"/> is set. 409 when already reported or own.</summary>
    Task<HttpStatusCode> ReportAsync(Guid communityId, Guid postId, Guid? commentId, CreateReportRequest request, CancellationToken cancellationToken);

    /// <summary>The moderators' queue; 403 for others.</summary>
    Task<ApiResult<List<ReportQueueItemResponse>>> ListReportsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<ApiResult<ReportCountResponse>> CountReportsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<HttpStatusCode> ResolveReportAsync(Guid communityId, ResolveReportRequest request, CancellationToken cancellationToken);

    /// <summary>Hides a post (or a comment) or shows it again; moderators only.</summary>
    Task<HttpStatusCode> SetHiddenAsync(Guid communityId, Guid postId, Guid? commentId, bool hidden, CancellationToken cancellationToken);

    /// <summary>CT-013: Keycloak accounts for system admins; <paramref name="status"/> is a <c>UserStatuses</c> value or null.</summary>
    Task<ApiResult<PagedResponse<AdminUserResponse>>> ListUsersAsync(
        string? search, string? status, int page, int pageSize, CancellationToken cancellationToken);

    Task<HttpStatusCode> SetUserLockedAsync(string userId, bool locked, CancellationToken cancellationToken);

    Task<HttpStatusCode> SetUserAdminAsync(string userId, bool isAdmin, CancellationToken cancellationToken);

    /// <summary>Starts or stops one email type; 404 for types that cannot be stopped (urgent posts).</summary>
    Task<HttpStatusCode> SetEmailSubscriptionAsync(string type, bool subscribed, CancellationToken cancellationToken);

    /// <summary>Adds the emoji, or removes it when the user already reacted with it (CT-071). 409 at 20 different emoji.</summary>
    Task<ApiResult<List<ReactionResponse>>> ToggleReactionAsync(Guid communityId, Guid postId, Guid? commentId, string emoji, CancellationToken cancellationToken);

    /// <summary>Titles of linked pages (CT-042). Empty when previews are unavailable (for example, rate limited).</summary>
    Task<IReadOnlyList<LinkPreviewResponse>> GetLinkPreviewsAsync(IReadOnlyList<string> urls, CancellationToken cancellationToken);

    /// <summary>Published posts, pinned first, newest first; <paramref name="channelId"/> null = whole community.</summary>
    /// <param name="communityId">The community.</param>
    /// <param name="channelId">One channel, or null for the whole community.</param>
    /// <param name="page">1-based page.</param>
    /// <param name="pageSize">Posts per page.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <param name="importantOnly">Only important and urgent posts (FR-27).</param>
    Task<ApiResult<PagedResponse<PostResponse>>> ListPostsAsync(
        Guid communityId, Guid? channelId, int page, int pageSize, CancellationToken cancellationToken, bool importantOnly = false);

    /// <summary>Important and urgent posts the user has not opened (FR-27). Null when it cannot be read.</summary>
    Task<UnreadCountResponse?> CountUnreadImportantAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>The home feed: posts of every community the user belongs to, each with its community name (CT-035).</summary>
    Task<ApiResult<PagedResponse<PostResponse>>> ListHomeFeedAsync(int page, int pageSize, CancellationToken cancellationToken, bool importantOnly = false);

    /// <summary>Unread important and urgent posts over the whole home feed (CT-035, FR-27). Null when it cannot be read.</summary>
    Task<UnreadCountResponse?> CountUnreadImportantHomeAsync(CancellationToken cancellationToken);

    /// <summary>The user opened the post (FR-23, FR-27).</summary>
    Task<HttpStatusCode> RecordPostViewAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>Posts whose end date has passed (FR-21: hidden from the feed, kept in the archive).</summary>
    Task<ApiResult<PagedResponse<PostResponse>>> ListArchivedPostsAsync(Guid communityId, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>400 when the time is not in the future, 403 without SchedulePost.</summary>
    Task<ApiResult<PostResponse>> SchedulePostAsync(Guid communityId, Guid postId, DateTimeOffset publishAt, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> UnschedulePostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> SetPostExpiryAsync(Guid communityId, Guid postId, DateTimeOffset? expiresAt, CancellationToken cancellationToken);

    /// <summary>FR-23 "Read". Pressing again changes nothing.</summary>
    Task<ApiResult<PostResponse>> ConfirmPostReadAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>403 for readers who are neither the author nor a moderator.</summary>
    Task<ApiResult<ReadStatsResponse>> GetReadStatsAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>The CSV file, or null when it may not be read.</summary>
    Task<byte[]?> DownloadReadStatsCsvAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>409 when a reminder went out less than 24 hours ago.</summary>
    Task<ApiResult<ReminderResponse>> RemindPostReadersAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>409 when the channel already has three pinned posts.</summary>
    Task<ApiResult<PostResponse>> SetPostPinnedAsync(Guid communityId, Guid postId, bool pinned, CancellationToken cancellationToken);

    Task<IReadOnlyList<PostResponse>> ListDraftsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> GetPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> CreatePostAsync(Guid communityId, Guid channelId, CreatePostRequest request, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> UpdatePostAsync(Guid communityId, Guid postId, UpdatePostRequest request, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> PublishPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    Task<HttpStatusCode> DeletePostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> RemoveAttachmentAsync(Guid communityId, Guid postId, Guid attachmentId, CancellationToken cancellationToken);

    Task<ApiResult<PostResponse>> RemovePostCoverAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>Starts a direct upload under an upload route (see <see cref="UploadPaths"/>). 413/415 explain refusals.</summary>
    Task<ApiResult<UploadTicketResponse>> StartUploadAsync(string uploadPath, StartUploadRequest request, CancellationToken cancellationToken);

    /// <summary>Finishes a direct upload; the feature answers with what it changed (for posts, the post).</summary>
    Task<ApiResult<TResult>> CompleteUploadAsync<TResult>(string uploadPath, CompleteUploadRequest request, CancellationToken cancellationToken)
        where TResult : class;

    Task<HttpStatusCode> AbortUploadAsync(string uploadPath, AbortUploadRequest request, CancellationToken cancellationToken);
}

/// <summary>Upload routes of the Api (CT-005): pass to the generic upload calls.</summary>
public static class UploadPaths
{
    public static string PostAttachments(Guid communityId, Guid postId) => $"api/communities/{communityId}/posts/{postId}/attachments";

    public static string PostCover(Guid communityId, Guid postId) => $"api/communities/{communityId}/posts/{postId}/cover";
}

/// <summary>Thrown when the user's tokens are gone (expired session, web app restarted): the page should sign in again.</summary>
public sealed class SessionExpiredException : Exception
{
    public SessionExpiredException()
        : base("The sign-in session has expired.")
    {
    }

    public SessionExpiredException(string message)
        : base(message)
    {
    }

    public SessionExpiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class ConeApiClient(HttpClient http, AuthenticationStateProvider authenticationState, IAccessTokenProvider tokens)
    : IConeApiClient
{
    public async Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(HttpMethod.Get, "api/me", cancellationToken).ConfigureAwait(false);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MeResponse>(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CommunityResponse>> ListCommunitiesAsync(CancellationToken cancellationToken)
    {
        var result = await SendAsync<List<CommunityResponse>>(HttpMethod.Get, "api/communities", null, cancellationToken).ConfigureAwait(false);
        return result.Value ?? [];
    }

    public Task<ApiResult<CommunityResponse>> GetCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Get, $"api/communities/{communityId}", null, cancellationToken);

    public Task<ApiResult<CommunityResponse>> CreateCommunityAsync(CreateCommunityRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, "api/communities", request, cancellationToken);

    public Task<ApiResult<CommunityResponse>> UpdateCommunityAsync(
        Guid communityId, UpdateCommunityRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Put, $"api/communities/{communityId}", request, cancellationToken);

    public Task<ApiResult<CommunityResponse>> SetCommunityArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, $"api/communities/{communityId}/{(archived ? "archive" : "restore")}", null, cancellationToken);

    public Task<ApiResult<CommunityResponse>> JoinCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, $"api/communities/{communityId}/join", null, cancellationToken);

    public async Task<IReadOnlyList<ChannelResponse>> ListChannelsAsync(Guid communityId, CancellationToken cancellationToken)
    {
        var result = await SendAsync<List<ChannelResponse>>(HttpMethod.Get, $"api/communities/{communityId}/channels", null, cancellationToken)
            .ConfigureAwait(false);
        return result.Value ?? [];
    }

    public Task<ApiResult<ChannelResponse>> CreateChannelAsync(Guid communityId, CreateChannelRequest request, CancellationToken cancellationToken) =>
        SendAsync<ChannelResponse>(HttpMethod.Post, $"api/communities/{communityId}/channels", request, cancellationToken);

    public Task<ApiResult<ChannelResponse>> UpdateChannelAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, CancellationToken cancellationToken) =>
        SendAsync<ChannelResponse>(HttpMethod.Put, $"api/communities/{communityId}/channels/{channelId}", request, cancellationToken);

    public Task<ApiResult<ChannelResponse>> SetChannelArchivedAsync(
        Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken) =>
        SendAsync<ChannelResponse>(
            HttpMethod.Post, $"api/communities/{communityId}/channels/{channelId}/{(archived ? "archive" : "restore")}", null, cancellationToken);

    public Task<ApiResult<List<ChannelResponse>>> ReorderChannelsAsync(
        Guid communityId, ReorderChannelsRequest request, CancellationToken cancellationToken) =>
        SendAsync<List<ChannelResponse>>(HttpMethod.Put, $"api/communities/{communityId}/channels/order", request, cancellationToken);

    public async Task<IReadOnlyList<MyInvitationResponse>> ListMyInvitationsAsync(CancellationToken cancellationToken) =>
        (await SendAsync<List<MyInvitationResponse>>(HttpMethod.Get, "api/me/invitations", null, cancellationToken).ConfigureAwait(false)).Value ?? [];

    public Task<HttpStatusCode> RespondToInvitationAsync(Guid invitationId, bool accept, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"api/me/invitations/{invitationId}/{(accept ? "accept" : "decline")}", null, cancellationToken);

    public Task<HttpStatusCode> RequestToJoinAsync(Guid communityId, string? message, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"api/communities/{communityId}/join-requests", new CreateJoinRequestRequest(message), cancellationToken);

    public Task<ApiResult<PagedResponse<MemberResponse>>> ListMembersAsync(
        Guid communityId, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = $"page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(search))
        {
            query += "&search=" + Uri.EscapeDataString(search.Trim());
        }

        return SendAsync<PagedResponse<MemberResponse>>(HttpMethod.Get, $"api/communities/{communityId}/members?{query}", null, cancellationToken);
    }

    public Task<HttpStatusCode> ChangeRoleAsync(Guid communityId, Guid userId, ChangeRoleRequest request, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Put, $"api/communities/{communityId}/members/{userId}/role", request, cancellationToken);

    public Task<HttpStatusCode> RemoveMemberAsync(Guid communityId, Guid userId, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Delete, $"api/communities/{communityId}/members/{userId}", null, cancellationToken);

    public Task<HttpStatusCode> LeaveCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"api/communities/{communityId}/leave", null, cancellationToken);

    public Task<ApiResult<InviteMembersResponse>> InviteMembersAsync(
        Guid communityId, InviteMembersRequest request, CancellationToken cancellationToken) =>
        SendAsync<InviteMembersResponse>(HttpMethod.Post, $"api/communities/{communityId}/invitations", request, cancellationToken);

    public async Task<IReadOnlyList<InvitationResponse>> ListInvitationsAsync(Guid communityId, CancellationToken cancellationToken) =>
        (await SendAsync<List<InvitationResponse>>(HttpMethod.Get, $"api/communities/{communityId}/invitations", null, cancellationToken)
            .ConfigureAwait(false)).Value ?? [];

    public Task<HttpStatusCode> CancelInvitationAsync(Guid communityId, Guid invitationId, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Delete, $"api/communities/{communityId}/invitations/{invitationId}", null, cancellationToken);

    public async Task<IReadOnlyList<JoinRequestResponse>> ListJoinRequestsAsync(Guid communityId, CancellationToken cancellationToken) =>
        (await SendAsync<List<JoinRequestResponse>>(HttpMethod.Get, $"api/communities/{communityId}/join-requests", null, cancellationToken)
            .ConfigureAwait(false)).Value ?? [];

    public Task<HttpStatusCode> DecideJoinRequestAsync(Guid communityId, Guid requestId, bool approve, CancellationToken cancellationToken) =>
        SendForStatusAsync(
            HttpMethod.Post, $"api/communities/{communityId}/join-requests/{requestId}/{(approve ? "approve" : "reject")}", null, cancellationToken);

    public async Task<IReadOnlyList<UserSummaryResponse>> SearchUsersAsync(string search, CancellationToken cancellationToken) =>
        (await SendAsync<List<UserSummaryResponse>>(HttpMethod.Get, $"api/users?search={Uri.EscapeDataString(search)}", null, cancellationToken)
            .ConfigureAwait(false)).Value ?? [];

    public Task<ApiResult<UploadTicketResponse>> StartCoverUploadAsync(
        Guid communityId, StartUploadRequest request, CancellationToken cancellationToken) =>
        SendAsync<UploadTicketResponse>(HttpMethod.Post, $"api/communities/{communityId}/cover/uploads", request, cancellationToken);

    public Task<ApiResult<CommunityResponse>> CompleteCoverUploadAsync(
        Guid communityId, CompleteUploadRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, $"api/communities/{communityId}/cover/uploads/complete", request, cancellationToken);

    public Task<HttpStatusCode> AbortCoverUploadAsync(Guid communityId, AbortUploadRequest request, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"api/communities/{communityId}/cover/uploads/abort", request, cancellationToken);

    public Task<ApiResult<CommunityResponse>> RemoveCoverAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Delete, $"api/communities/{communityId}/cover", null, cancellationToken);

    public Task<ApiResult<CommentListResponse>> ListCommentsAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<CommentListResponse>(HttpMethod.Get, $"api/communities/{communityId}/posts/{postId}/comments", null, cancellationToken);

    public Task<ApiResult<CommentListResponse>> CreateCommentAsync(
        Guid communityId, Guid postId, CreateCommentRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommentListResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/comments", request, cancellationToken);

    public Task<ApiResult<CommentListResponse>> UpdateCommentAsync(
        Guid communityId, Guid postId, Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommentListResponse>(HttpMethod.Put, $"api/communities/{communityId}/posts/{postId}/comments/{commentId}", request, cancellationToken);

    public Task<HttpStatusCode> DeleteCommentAsync(Guid communityId, Guid postId, Guid commentId, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Delete, $"api/communities/{communityId}/posts/{postId}/comments/{commentId}", null, cancellationToken);

    public Task<ApiResult<CommentListResponse>> SetCommentsEnabledAsync(Guid communityId, Guid postId, bool enabled, CancellationToken cancellationToken) =>
        SendAsync<CommentListResponse>(
            HttpMethod.Put, $"api/communities/{communityId}/posts/{postId}/comments/settings", new SetCommentsEnabledRequest(enabled), cancellationToken);

    public Task<HttpStatusCode> SetPostSavedAsync(Guid communityId, Guid postId, bool saved, CancellationToken cancellationToken) =>
        SendForStatusAsync(saved ? HttpMethod.Put : HttpMethod.Delete, $"api/communities/{communityId}/posts/{postId}/bookmark", null, cancellationToken);

    public Task<ApiResult<PagedResponse<SavedItemResponse>>> ListBookmarksAsync(
        string? type, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = $"page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(type))
        {
            query += "&type=" + Uri.EscapeDataString(type);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query += "&search=" + Uri.EscapeDataString(search.Trim());
        }

        return SendAsync<PagedResponse<SavedItemResponse>>(HttpMethod.Get, $"api/me/bookmarks?{query}", null, cancellationToken);
    }

    public Task<HttpStatusCode> ReportAsync(Guid communityId, Guid postId, Guid? commentId, CreateReportRequest request, CancellationToken cancellationToken) =>
        SendForStatusAsync(
            HttpMethod.Post,
            commentId is { } comment
                ? $"api/communities/{communityId}/posts/{postId}/comments/{comment}/reports"
                : $"api/communities/{communityId}/posts/{postId}/reports",
            request,
            cancellationToken);

    public Task<ApiResult<List<ReportQueueItemResponse>>> ListReportsAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<List<ReportQueueItemResponse>>(HttpMethod.Get, $"api/communities/{communityId}/reports", null, cancellationToken);

    public Task<ApiResult<ReportCountResponse>> CountReportsAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<ReportCountResponse>(HttpMethod.Get, $"api/communities/{communityId}/reports/count", null, cancellationToken);

    public Task<HttpStatusCode> ResolveReportAsync(Guid communityId, ResolveReportRequest request, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"api/communities/{communityId}/reports/resolve", request, cancellationToken);

    public Task<ApiResult<PagedResponse<AdminUserResponse>>> ListUsersAsync(
        string? search, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = $"api/admin/users?page={page}&pageSize={pageSize}"
            + (string.IsNullOrWhiteSpace(search) ? string.Empty : $"&search={Uri.EscapeDataString(search.Trim())}")
            + (string.IsNullOrEmpty(status) ? string.Empty : $"&status={Uri.EscapeDataString(status)}");
        return SendAsync<PagedResponse<AdminUserResponse>>(HttpMethod.Get, query, null, cancellationToken);
    }

    public Task<HttpStatusCode> SetUserLockedAsync(string userId, bool locked, CancellationToken cancellationToken) =>
        SendForStatusAsync(locked ? HttpMethod.Put : HttpMethod.Delete, $"api/admin/users/{Uri.EscapeDataString(userId)}/locked", null, cancellationToken);

    public Task<HttpStatusCode> SetUserAdminAsync(string userId, bool isAdmin, CancellationToken cancellationToken) =>
        SendForStatusAsync(isAdmin ? HttpMethod.Put : HttpMethod.Delete, $"api/admin/users/{Uri.EscapeDataString(userId)}/admin", null, cancellationToken);

    public Task<HttpStatusCode> SetHiddenAsync(Guid communityId, Guid postId, Guid? commentId, bool hidden, CancellationToken cancellationToken) =>
        SendForStatusAsync(
            hidden ? HttpMethod.Put : HttpMethod.Delete,
            commentId is { } comment
                ? $"api/communities/{communityId}/posts/{postId}/comments/{comment}/hidden"
                : $"api/communities/{communityId}/posts/{postId}/hidden",
            null,
            cancellationToken);

    public Task<ApiResult<List<EmailSubscriptionResponse>>> ListEmailSubscriptionsAsync(CancellationToken cancellationToken) =>
        SendAsync<List<EmailSubscriptionResponse>>(HttpMethod.Get, "api/me/email-subscriptions", null, cancellationToken);

    public Task<HttpStatusCode> SetEmailSubscriptionAsync(string type, bool subscribed, CancellationToken cancellationToken) =>
        SendForStatusAsync(
            subscribed ? HttpMethod.Put : HttpMethod.Delete, $"api/me/email-subscriptions/{Uri.EscapeDataString(type)}", null, cancellationToken);

    public Task<ApiResult<List<ReactionResponse>>> ToggleReactionAsync(
        Guid communityId, Guid postId, Guid? commentId, string emoji, CancellationToken cancellationToken) =>
        SendAsync<List<ReactionResponse>>(
            HttpMethod.Post,
            commentId is { } comment
                ? $"api/communities/{communityId}/posts/{postId}/comments/{comment}/reactions"
                : $"api/communities/{communityId}/posts/{postId}/reactions",
            new ToggleReactionRequest(emoji),
            cancellationToken);

    public async Task<IReadOnlyList<LinkPreviewResponse>> GetLinkPreviewsAsync(IReadOnlyList<string> urls, CancellationToken cancellationToken) =>
        (await SendAsync<List<LinkPreviewResponse>>(HttpMethod.Post, "api/content/link-previews", new LinkPreviewRequest(urls), cancellationToken)
            .ConfigureAwait(false)).Value ?? [];

    public async Task<string?> CleanHtmlAsync(string html, string profile, CancellationToken cancellationToken) =>
        (await SendAsync<CleanHtmlResponse>(HttpMethod.Post, "api/content/clean", new CleanHtmlRequest(html, profile), cancellationToken)
            .ConfigureAwait(false)).Value?.Html;

    public Task<ApiResult<PagedResponse<PostResponse>>> ListPostsAsync(
        Guid communityId, Guid? channelId, int page, int pageSize, CancellationToken cancellationToken, bool importantOnly = false)
    {
        var path = channelId is { } channel ? $"api/communities/{communityId}/channels/{channel}/posts" : $"api/communities/{communityId}/posts";
        var filter = importantOnly ? "&important=true" : string.Empty;
        return SendAsync<PagedResponse<PostResponse>>(HttpMethod.Get, $"{path}?page={page}&pageSize={pageSize}{filter}", null, cancellationToken);
    }

    public async Task<UnreadCountResponse?> CountUnreadImportantAsync(Guid communityId, CancellationToken cancellationToken) =>
        (await SendAsync<UnreadCountResponse>(HttpMethod.Get, $"api/communities/{communityId}/posts/important/unread", null, cancellationToken)
            .ConfigureAwait(false)).Value;

    public Task<ApiResult<PagedResponse<PostResponse>>> ListHomeFeedAsync(
        int page, int pageSize, CancellationToken cancellationToken, bool importantOnly = false) =>
        SendAsync<PagedResponse<PostResponse>>(
            HttpMethod.Get, $"api/me/feed?page={page}&pageSize={pageSize}{(importantOnly ? "&important=true" : string.Empty)}", null, cancellationToken);

    public async Task<UnreadCountResponse?> CountUnreadImportantHomeAsync(CancellationToken cancellationToken) =>
        (await SendAsync<UnreadCountResponse>(HttpMethod.Get, "api/me/feed/important/unread", null, cancellationToken).ConfigureAwait(false)).Value;

    public Task<HttpStatusCode> RecordPostViewAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/view", null, cancellationToken);

    public Task<ApiResult<PagedResponse<PostResponse>>> ListArchivedPostsAsync(Guid communityId, int page, int pageSize, CancellationToken cancellationToken) =>
        SendAsync<PagedResponse<PostResponse>>(HttpMethod.Get, $"api/communities/{communityId}/posts/archive?page={page}&pageSize={pageSize}", null, cancellationToken);

    public Task<ApiResult<PostResponse>> SchedulePostAsync(Guid communityId, Guid postId, DateTimeOffset publishAt, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/schedule", new SchedulePostRequest(publishAt), cancellationToken);

    public Task<ApiResult<PostResponse>> UnschedulePostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/unschedule", null, cancellationToken);

    public Task<ApiResult<PostResponse>> SetPostExpiryAsync(Guid communityId, Guid postId, DateTimeOffset? expiresAt, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Put, $"api/communities/{communityId}/posts/{postId}/expiry", new SetPostExpiryRequest(expiresAt), cancellationToken);

    public Task<ApiResult<PostResponse>> ConfirmPostReadAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/confirm", null, cancellationToken);

    public Task<ApiResult<ReadStatsResponse>> GetReadStatsAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<ReadStatsResponse>(HttpMethod.Get, $"api/communities/{communityId}/posts/{postId}/reads", null, cancellationToken);

    public async Task<byte[]?> DownloadReadStatsCsvAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(HttpMethod.Get, $"api/communities/{communityId}/posts/{postId}/reads.csv", cancellationToken).ConfigureAwait(false);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new SessionExpiredException();
        }

        return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false) : null;
    }

    public Task<ApiResult<ReminderResponse>> RemindPostReadersAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<ReminderResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/remind", null, cancellationToken);

    public Task<ApiResult<PostResponse>> SetPostPinnedAsync(Guid communityId, Guid postId, bool pinned, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/{(pinned ? "pin" : "unpin")}", null, cancellationToken);

    public async Task<IReadOnlyList<PostResponse>> ListDraftsAsync(Guid communityId, CancellationToken cancellationToken) =>
        (await SendAsync<List<PostResponse>>(HttpMethod.Get, $"api/communities/{communityId}/posts/drafts", null, cancellationToken)
            .ConfigureAwait(false)).Value ?? [];

    public Task<ApiResult<PostResponse>> GetPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Get, $"api/communities/{communityId}/posts/{postId}", null, cancellationToken);

    public Task<ApiResult<PostResponse>> CreatePostAsync(Guid communityId, Guid channelId, CreatePostRequest request, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Post, $"api/communities/{communityId}/channels/{channelId}/posts", request, cancellationToken);

    public Task<ApiResult<PostResponse>> UpdatePostAsync(Guid communityId, Guid postId, UpdatePostRequest request, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Put, $"api/communities/{communityId}/posts/{postId}", request, cancellationToken);

    public Task<ApiResult<PostResponse>> PublishPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Post, $"api/communities/{communityId}/posts/{postId}/publish", null, cancellationToken);

    public Task<HttpStatusCode> DeletePostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Delete, $"api/communities/{communityId}/posts/{postId}", null, cancellationToken);

    public Task<ApiResult<PostResponse>> RemoveAttachmentAsync(Guid communityId, Guid postId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Delete, $"api/communities/{communityId}/posts/{postId}/attachments/{attachmentId}", null, cancellationToken);

    public Task<ApiResult<PostResponse>> RemovePostCoverAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        SendAsync<PostResponse>(HttpMethod.Delete, $"api/communities/{communityId}/posts/{postId}/cover", null, cancellationToken);

    public Task<ApiResult<UploadTicketResponse>> StartUploadAsync(string uploadPath, StartUploadRequest request, CancellationToken cancellationToken) =>
        SendAsync<UploadTicketResponse>(HttpMethod.Post, $"{uploadPath}/uploads", request, cancellationToken);

    public Task<ApiResult<TResult>> CompleteUploadAsync<TResult>(string uploadPath, CompleteUploadRequest request, CancellationToken cancellationToken)
        where TResult : class =>
        SendAsync<TResult>(HttpMethod.Post, $"{uploadPath}/uploads/complete", request, cancellationToken);

    public Task<HttpStatusCode> AbortUploadAsync(string uploadPath, AbortUploadRequest request, CancellationToken cancellationToken) =>
        SendForStatusAsync(HttpMethod.Post, $"{uploadPath}/uploads/abort", request, cancellationToken);

    /// <summary>For calls answered with 204 No Content: the status tells the outcome; 401 and 5xx throw.</summary>
    private async Task<HttpStatusCode> SendForStatusAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(method, path, cancellationToken).ConfigureAwait(false);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new SessionExpiredException();
        }

        if ((int)response.StatusCode >= 500)
        {
            response.EnsureSuccessStatusCode();
        }

        return response.StatusCode;
    }

    /// <summary>Business failures (4xx except 401) come back as a result; 401 and 5xx throw.</summary>
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
        where T : class
    {
        using var request = await CreateRequestAsync(method, path, cancellationToken).ConfigureAwait(false);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new SessionExpiredException();
        }

        if ((int)response.StatusCode is >= 400 and < 500)
        {
            return new ApiResult<T>(response.StatusCode, null);
        }

        response.EnsureSuccessStatusCode();
        var value = await response.Content.ReadFromJsonAsync<T>(cancellationToken).ConfigureAwait(false);
        return new ApiResult<T>(response.StatusCode, value);
    }

    private async Task<HttpRequestMessage> CreateRequestAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        var state = await authenticationState.GetAuthenticationStateAsync().ConfigureAwait(false);
        var accessToken = await tokens.GetAccessTokenAsync(state.User, cancellationToken).ConfigureAwait(false)
            ?? throw new SessionExpiredException();

        var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }
}
