using System.Net;
using COne.Contracts.Communities;
using COne.Contracts.Content;
using COne.Contracts.Files;
using COne.Contracts.Moderation;
using COne.Contracts.Notifications;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Web.Api;

namespace COne.Web.Tests.Communities;

/// <summary>In-memory Api for component tests. Set the results, then inspect what the page sent.</summary>
internal sealed class FakeConeApiClient : IConeApiClient
{
    public List<CommunityResponse> Directory { get; } = [];

    public ApiResult<CommunityResponse> Community { get; set; } = new(HttpStatusCode.NotFound, null);

    public ApiResult<CommunityResponse>? CreateResult { get; set; }

    public CreateCommunityRequest? Created { get; private set; }

    public UpdateCommunityRequest? Updated { get; private set; }

    public bool? Archived { get; private set; }

    public bool Joined { get; private set; }

    public MeResponse? Me { get; set; }

    public Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken) => Task.FromResult(Me);

    public List<MyInvitationResponse> MyInvitations { get; } = [];

    public List<MemberResponse> Members { get; } = [];

    public List<InvitationResponse> PendingInvitations { get; } = [];

    public List<JoinRequestResponse> JoinRequests { get; } = [];

    public List<UserSummaryResponse> People { get; } = [];

    public HttpStatusCode StatusToReturn { get; set; } = HttpStatusCode.NoContent;

    public List<string> Calls { get; } = [];

    public InviteMembersRequest? Invitation { get; private set; }

    public ChangeRoleRequest? RoleChange { get; private set; }

    public string? MemberSearch { get; private set; }

    public Task<IReadOnlyList<MyInvitationResponse>> ListMyInvitationsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MyInvitationResponse>>([.. MyInvitations]);

    public Task<HttpStatusCode> RespondToInvitationAsync(Guid invitationId, bool accept, CancellationToken cancellationToken)
    {
        Calls.Add($"{(accept ? "accept" : "decline")}:{invitationId}");
        MyInvitations.RemoveAll(i => i.Id == invitationId);
        return Task.FromResult(StatusToReturn);
    }

    public Task<HttpStatusCode> RequestToJoinAsync(Guid communityId, string? message, CancellationToken cancellationToken)
    {
        Calls.Add($"request:{communityId}");
        for (var i = 0; i < Directory.Count; i++)
        {
            if (Directory[i].Id == communityId)
            {
                Directory[i] = Directory[i] with { JoinRequestPending = true };
            }
        }

        return Task.FromResult(StatusToReturn);
    }

    public Task<ApiResult<PagedResponse<MemberResponse>>> ListMembersAsync(
        Guid communityId, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        MemberSearch = search;
        var matching = Members.Where(m => string.IsNullOrWhiteSpace(search) || m.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        var items = matching.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new ApiResult<PagedResponse<MemberResponse>>(
            HttpStatusCode.OK, new PagedResponse<MemberResponse>(items, matching.Count, page, pageSize)));
    }

    public Task<HttpStatusCode> ChangeRoleAsync(Guid communityId, Guid userId, ChangeRoleRequest request, CancellationToken cancellationToken)
    {
        RoleChange = request;
        Calls.Add($"role:{userId}:{request.Role}");
        return Task.FromResult(StatusToReturn);
    }

    public Task<HttpStatusCode> RemoveMemberAsync(Guid communityId, Guid userId, CancellationToken cancellationToken)
    {
        Calls.Add($"remove:{userId}");
        if (StatusToReturn == HttpStatusCode.NoContent)
        {
            Members.RemoveAll(m => m.UserId == userId);
        }

        return Task.FromResult(StatusToReturn);
    }

    public Task<HttpStatusCode> LeaveCommunityAsync(Guid communityId, CancellationToken cancellationToken)
    {
        Calls.Add($"leave:{communityId}");
        return Task.FromResult(StatusToReturn);
    }

    public Task<ApiResult<InviteMembersResponse>> InviteMembersAsync(Guid communityId, InviteMembersRequest request, CancellationToken cancellationToken)
    {
        Invitation = request;
        var emails = request.Emails.SelectMany(e => e.Split(['\n', ',', ' '], StringSplitOptions.RemoveEmptyEntries)).ToList();
        var known = People.Select(p => p.Email).ToHashSet();
        return Task.FromResult(new ApiResult<InviteMembersResponse>(HttpStatusCode.OK, new InviteMembersResponse(
            [.. emails.Where(known.Contains)], [.. emails.Where(e => !known.Contains(e))], [], [])));
    }

    public Task<IReadOnlyList<InvitationResponse>> ListInvitationsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<InvitationResponse>>([.. PendingInvitations]);

    public Task<HttpStatusCode> CancelInvitationAsync(Guid communityId, Guid invitationId, CancellationToken cancellationToken)
    {
        Calls.Add($"cancel:{invitationId}");
        PendingInvitations.RemoveAll(i => i.Id == invitationId);
        return Task.FromResult(StatusToReturn);
    }

    public Task<IReadOnlyList<JoinRequestResponse>> ListJoinRequestsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<JoinRequestResponse>>([.. JoinRequests]);

    public Task<HttpStatusCode> DecideJoinRequestAsync(Guid communityId, Guid requestId, bool approve, CancellationToken cancellationToken)
    {
        Calls.Add($"{(approve ? "approve" : "reject")}:{requestId}");
        JoinRequests.RemoveAll(r => r.Id == requestId);
        return Task.FromResult(StatusToReturn);
    }

    public Task<IReadOnlyList<UserSummaryResponse>> SearchUsersAsync(string search, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserSummaryResponse>>(
            [.. People.Where(p => p.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) || p.Email.Contains(search, StringComparison.OrdinalIgnoreCase))]);

    public ApiResult<UploadTicketResponse> CoverTicket { get; set; } = new(
        HttpStatusCode.OK, new UploadTicketResponse("covers/key.png", "image/png", new Uri("https://site.test/cone-uploads/covers/key.png"), null, 10, [], DateTimeOffset.UnixEpoch));

    public StartUploadRequest? CoverStarted { get; private set; }

    public CompleteUploadRequest? CoverCompleted { get; private set; }

    public Task<ApiResult<UploadTicketResponse>> StartCoverUploadAsync(Guid communityId, StartUploadRequest request, CancellationToken cancellationToken)
    {
        CoverStarted = request;
        return Task.FromResult(CoverTicket);
    }

    public Task<ApiResult<CommunityResponse>> CompleteCoverUploadAsync(Guid communityId, CompleteUploadRequest request, CancellationToken cancellationToken)
    {
        CoverCompleted = request;
        var current = Community.Value ?? Sample("Cover", "Owner");
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, current with { CoverImageUrl = "https://site.test/cone-uploads/covers/key.png?sig" }));
    }

    public Task<HttpStatusCode> AbortCoverUploadAsync(Guid communityId, AbortUploadRequest request, CancellationToken cancellationToken)
    {
        Calls.Add($"abort:{request.UploadId}");
        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public Task<ApiResult<CommunityResponse>> RemoveCoverAsync(Guid communityId, CancellationToken cancellationToken)
    {
        Calls.Add("remove-cover");
        var current = Community.Value ?? Sample("Cover", "Owner");
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, current with { CoverImageUrl = null }));
    }

    public string? CleanedHtml { get; set; } = "<p>clean</p>";

    public List<(string Html, string Profile)> CleanRequests { get; } = [];

    public CommentListResponse? CommentList { get; set; }

    public HttpStatusCode CommentStatus { get; set; } = HttpStatusCode.Created;

    public List<CreateCommentRequest> CreatedComments { get; } = [];

    public List<Guid> DeletedComments { get; } = [];

    public int CommentListCalls { get; private set; }

    public Task<ApiResult<CommentListResponse>> ListCommentsAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        CommentListCalls++;
        return Task.FromResult(CommentList is { } list
            ? new ApiResult<CommentListResponse>(HttpStatusCode.OK, list)
            : new ApiResult<CommentListResponse>(HttpStatusCode.NotFound, null));
    }

    public Task<ApiResult<CommentListResponse>> CreateCommentAsync(Guid communityId, Guid postId, CreateCommentRequest request, CancellationToken cancellationToken)
    {
        CreatedComments.Add(request);
        if (CommentStatus != HttpStatusCode.Created || CommentList is not { } list)
        {
            return Task.FromResult(new ApiResult<CommentListResponse>(CommentStatus, null));
        }

        var comment = SampleComment("Me", request.BodyHtml) with { ParentId = request.ParentId };
        CommentList = request.ParentId is { } parent
            ? list with { Comments = [.. list.Comments.Select(c => c.Id == parent ? c with { Replies = [.. c.Replies, comment] } : c)], Count = list.Count + 1 }
            : list with { Comments = [.. list.Comments, comment], Count = list.Count + 1 };
        return Task.FromResult(new ApiResult<CommentListResponse>(HttpStatusCode.Created, CommentList));
    }

    public Task<ApiResult<CommentListResponse>> UpdateCommentAsync(
        Guid communityId, Guid postId, Guid commentId, UpdateCommentRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(CommentList is { } list
            ? new ApiResult<CommentListResponse>(HttpStatusCode.OK, CommentList = list with
            {
                Comments = [.. list.Comments.Select(c => c.Id == commentId ? c with { BodyHtml = request.BodyHtml, EditedAt = DateTimeOffset.UnixEpoch } : c)],
            })
            : new ApiResult<CommentListResponse>(HttpStatusCode.NotFound, null));

    public Task<HttpStatusCode> DeleteCommentAsync(Guid communityId, Guid postId, Guid commentId, CancellationToken cancellationToken)
    {
        DeletedComments.Add(commentId);
        if (CommentList is { } list)
        {
            CommentList = list with { Comments = [.. list.Comments.Where(c => c.Id != commentId)], Count = list.Count - 1 };
        }

        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public Task<ApiResult<CommentListResponse>> SetCommentsEnabledAsync(Guid communityId, Guid postId, bool enabled, CancellationToken cancellationToken) =>
        Task.FromResult(CommentList is { } list
            ? new ApiResult<CommentListResponse>(HttpStatusCode.OK, CommentList = list with { CommentsEnabled = enabled, CanComment = enabled })
            : new ApiResult<CommentListResponse>(HttpStatusCode.NotFound, null));

    public static CommentResponse SampleComment(string author, string html, bool canEdit = true, bool canDelete = true) =>
        new(Guid.CreateVersion7(), Guid.Empty, null, Guid.CreateVersion7(), author, html, DateTimeOffset.UnixEpoch, null, false, canEdit, canDelete, []);

    public List<(Guid PostId, bool Saved)> SavedChanges { get; } = [];

    public List<SavedItemResponse> SavedItems { get; } = [];

    public string? BookmarkSearch { get; private set; }

    public Task<HttpStatusCode> SetPostSavedAsync(Guid communityId, Guid postId, bool saved, CancellationToken cancellationToken)
    {
        SavedChanges.Add((postId, saved));
        if (!saved)
        {
            SavedItems.RemoveAll(i => i.TargetId == postId);
        }

        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public Task<ApiResult<PagedResponse<SavedItemResponse>>> ListBookmarksAsync(
        string? type, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        BookmarkSearch = search;
        var matching = SavedItems.Where(i => string.IsNullOrWhiteSpace(search) || i.Title.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        var items = matching.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new ApiResult<PagedResponse<SavedItemResponse>>(
            HttpStatusCode.OK, new PagedResponse<SavedItemResponse>(items, matching.Count, page, pageSize)));
    }

    public List<(Guid PostId, Guid? CommentId, CreateReportRequest Request)> Reports { get; } = [];

    public HttpStatusCode ReportStatus { get; set; } = HttpStatusCode.NoContent;

    public List<ReportQueueItemResponse> ReportQueue { get; } = [];

    public List<ResolveReportRequest> Resolutions { get; } = [];

    public HttpStatusCode ResolveStatus { get; set; } = HttpStatusCode.NoContent;

    public List<(Guid PostId, Guid? CommentId, bool Hidden)> HiddenChanges { get; } = [];

    public Task<HttpStatusCode> ReportAsync(Guid communityId, Guid postId, Guid? commentId, CreateReportRequest request, CancellationToken cancellationToken)
    {
        Reports.Add((postId, commentId, request));
        return Task.FromResult(ReportStatus);
    }

    public Task<ApiResult<List<ReportQueueItemResponse>>> ListReportsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult(new ApiResult<List<ReportQueueItemResponse>>(HttpStatusCode.OK, [.. ReportQueue]));

    public Task<ApiResult<ReportCountResponse>> CountReportsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult(new ApiResult<ReportCountResponse>(HttpStatusCode.OK, new ReportCountResponse(ReportQueue.Count)));

    public Task<HttpStatusCode> ResolveReportAsync(Guid communityId, ResolveReportRequest request, CancellationToken cancellationToken)
    {
        Resolutions.Add(request);
        ReportQueue.RemoveAll(i => i.TargetId == (request.CommentId ?? request.PostId));
        return Task.FromResult(ResolveStatus);
    }

    public Task<HttpStatusCode> SetHiddenAsync(Guid communityId, Guid postId, Guid? commentId, bool hidden, CancellationToken cancellationToken)
    {
        HiddenChanges.Add((postId, commentId, hidden));
        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public List<EmailSubscriptionResponse> EmailSubscriptions { get; } = [];

    public List<(string Type, bool Subscribed)> EmailSubscriptionChanges { get; } = [];

    public Task<ApiResult<List<EmailSubscriptionResponse>>> ListEmailSubscriptionsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new ApiResult<List<EmailSubscriptionResponse>>(HttpStatusCode.OK, [.. EmailSubscriptions]));

    public Task<HttpStatusCode> SetEmailSubscriptionAsync(string type, bool subscribed, CancellationToken cancellationToken)
    {
        var index = EmailSubscriptions.FindIndex(s => s.Type == type);
        if (index < 0)
        {
            return Task.FromResult(HttpStatusCode.NotFound);
        }

        EmailSubscriptions[index] = EmailSubscriptions[index] with { Subscribed = subscribed };
        EmailSubscriptionChanges.Add((type, subscribed));
        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public static SavedItemResponse SampleSaved(string title, string importance = "Normal") =>
        new(Guid.CreateVersion7(), "Post", Guid.CreateVersion7(), Guid.CreateVersion7(), "Team", title, importance, DateTimeOffset.UnixEpoch);

    public List<(Guid PostId, Guid? CommentId, string Emoji)> ToggledReactions { get; } = [];

    public HttpStatusCode ReactionStatus { get; set; } = HttpStatusCode.OK;

    /// <summary>Toggles like the Api: the current user's reaction is added or removed.</summary>
    public Task<ApiResult<List<ReactionResponse>>> ToggleReactionAsync(
        Guid communityId, Guid postId, Guid? commentId, string emoji, CancellationToken cancellationToken)
    {
        ToggledReactions.Add((postId, commentId, emoji));
        if (ReactionStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<List<ReactionResponse>>(ReactionStatus, null));
        }

        var key = commentId ?? postId;
        var current = ReactionState.GetValueOrDefault(key) ?? [];
        var existing = current.FirstOrDefault(r => r.Emoji == emoji);
        current = existing switch
        {
            { Mine: true, Count: 1 } => [.. current.Where(r => r.Emoji != emoji)],
            { Mine: true } => [.. current.Select(r => r.Emoji == emoji ? r with { Count = r.Count - 1, Mine = false, People = [.. r.People.Skip(1)] } : r)],
            { } => [.. current.Select(r => r.Emoji == emoji ? r with { Count = r.Count + 1, Mine = true, People = ["Me", .. r.People] } : r)],
            null => [.. current, new ReactionResponse(emoji, 1, true, ["Me"])],
        };
        ReactionState[key] = current;
        return Task.FromResult(new ApiResult<List<ReactionResponse>>(HttpStatusCode.OK, current));
    }

    public Dictionary<Guid, List<ReactionResponse>> ReactionState { get; } = [];

    public Dictionary<string, string?> LinkTitles { get; } = [];

    public List<IReadOnlyList<string>> PreviewRequests { get; } = [];

    public Task<IReadOnlyList<LinkPreviewResponse>> GetLinkPreviewsAsync(IReadOnlyList<string> urls, CancellationToken cancellationToken)
    {
        PreviewRequests.Add(urls);
        return Task.FromResult<IReadOnlyList<LinkPreviewResponse>>(
            [.. urls.Select(u => new LinkPreviewResponse(u, new Uri(u).Host, LinkTitles.GetValueOrDefault(u)))]);
    }

    public Task<string?> CleanHtmlAsync(string html, string profile, CancellationToken cancellationToken)
    {
        CleanRequests.Add((html, profile));
        return Task.FromResult(CleanedHtml);
    }

    public List<PostResponse> Posts { get; } = [];

    public List<CreatePostRequest> CreatedPosts { get; } = [];

    public List<UpdatePostRequest> UpdatedPosts { get; } = [];

    public List<StartUploadRequest> StartedUploads { get; } = [];

    public List<CompleteUploadRequest> CompletedUploads { get; } = [];

    public HttpStatusCode PostStatusToReturn { get; set; } = HttpStatusCode.OK;

    public HttpStatusCode CompleteUploadStatus { get; set; } = HttpStatusCode.OK;

    private PostResponse? Find(Guid postId) => Posts.FirstOrDefault(p => p.Id == postId);

    private void Store(PostResponse post)
    {
        Posts.RemoveAll(p => p.Id == post.Id);
        Posts.Add(post);
    }

    public int UnreadImportant { get; set; }

    public List<Guid> ViewedPosts { get; } = [];

    public Task<UnreadCountResponse?> CountUnreadImportantAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult<UnreadCountResponse?>(new UnreadCountResponse(UnreadImportant));

    public List<AdminUserResponse> AdminUsers { get; } = [];

    public List<(string? Search, string? Status, int Page)> UserQueries { get; } = [];

    public List<string> UserChanges { get; } = [];

    public HttpStatusCode UserChangeStatus { get; set; } = HttpStatusCode.NoContent;

    public Task<ApiResult<PagedResponse<AdminUserResponse>>> ListUsersAsync(
        string? search, string? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        UserQueries.Add((search, status, page));
        var matching = AdminUsers
            .Where(u => (search is null || u.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) || u.Email.Contains(search, StringComparison.OrdinalIgnoreCase))
                        && (status is null || u.Status == status))
            .ToList();
        var items = matching.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new ApiResult<PagedResponse<AdminUserResponse>>(
            HttpStatusCode.OK, new PagedResponse<AdminUserResponse>(items, matching.Count, page, pageSize)));
    }

    public Task<HttpStatusCode> SetUserLockedAsync(string userId, bool locked, CancellationToken cancellationToken)
    {
        UserChanges.Add($"{(locked ? "lock" : "unlock")}:{userId}");
        if (UserChangeStatus == HttpStatusCode.NoContent)
        {
            var index = AdminUsers.FindIndex(u => u.Id == userId);
            AdminUsers[index] = AdminUsers[index] with { Status = locked ? UserStatuses.Locked : UserStatuses.Active };
        }

        return Task.FromResult(UserChangeStatus);
    }

    public Task<HttpStatusCode> SetUserAdminAsync(string userId, bool isAdmin, CancellationToken cancellationToken)
    {
        UserChanges.Add($"{(isAdmin ? "grant" : "revoke")}:{userId}");
        if (UserChangeStatus == HttpStatusCode.NoContent)
        {
            var index = AdminUsers.FindIndex(u => u.Id == userId);
            AdminUsers[index] = AdminUsers[index] with { IsAdmin = isAdmin };
        }

        return Task.FromResult(UserChangeStatus);
    }

    public int UnreadImportantHome { get; set; }

    public List<(Guid CommunityId, Guid PostId)> ConfirmedPosts { get; } = [];

    public List<bool> HomeFeedRequests { get; } = [];

    public Task<ApiResult<PagedResponse<PostResponse>>> ListHomeFeedAsync(
        int page, int pageSize, CancellationToken cancellationToken, bool importantOnly = false)
    {
        HomeFeedRequests.Add(importantOnly);
        var published = Posts.Where(p => p.Status == PostStatuses.Published && (!importantOnly || p.Importance != PostImportances.Normal)).ToList();
        var items = published.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new ApiResult<PagedResponse<PostResponse>>(HttpStatusCode.OK, new PagedResponse<PostResponse>(items, published.Count, page, pageSize)));
    }

    public Task<UnreadCountResponse?> CountUnreadImportantHomeAsync(CancellationToken cancellationToken) =>
        Task.FromResult<UnreadCountResponse?>(new UnreadCountResponse(UnreadImportantHome));

    public Task<HttpStatusCode> RecordPostViewAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ViewedPosts.Add(postId);
        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public Task<ApiResult<PagedResponse<PostResponse>>> ListPostsAsync(
        Guid communityId, Guid? channelId, int page, int pageSize, CancellationToken cancellationToken, bool importantOnly = false)
    {
        var published = Posts.Where(p => p.Status == PostStatuses.Published && (channelId is null || p.ChannelId == channelId)
                                         && (!importantOnly || p.Importance != PostImportances.Normal))
            .OrderByDescending(p => p.PublishedAt).ToList();
        var items = published.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new ApiResult<PagedResponse<PostResponse>>(HttpStatusCode.OK, new PagedResponse<PostResponse>(items, published.Count, page, pageSize)));
    }

    public Task<IReadOnlyList<PostResponse>> ListDraftsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PostResponse>>([.. Posts.Where(p => p.Status != PostStatuses.Published)]);

    public List<PostResponse> ArchivedPosts { get; } = [];

    public HttpStatusCode ScheduleStatus { get; set; } = HttpStatusCode.OK;

    public HttpStatusCode PinStatus { get; set; } = HttpStatusCode.OK;

    public DateTimeOffset? ScheduledAt { get; private set; }

    public List<DateTimeOffset?> ExpirySet { get; } = [];

    public Task<ApiResult<PagedResponse<PostResponse>>> ListArchivedPostsAsync(Guid communityId, int page, int pageSize, CancellationToken cancellationToken) =>
        Task.FromResult(new ApiResult<PagedResponse<PostResponse>>(HttpStatusCode.OK, new PagedResponse<PostResponse>([.. ArchivedPosts], ArchivedPosts.Count, page, pageSize)));

    public Task<ApiResult<PostResponse>> SchedulePostAsync(Guid communityId, Guid postId, DateTimeOffset publishAt, CancellationToken cancellationToken)
    {
        ScheduledAt = publishAt;
        if (ScheduleStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<PostResponse>(ScheduleStatus, null));
        }

        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Draft)) with { Status = PostStatuses.Scheduled, ScheduledFor = publishAt };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<PostResponse>> UnschedulePostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        Calls.Add($"unschedule:{postId}");
        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Draft)) with { Status = PostStatuses.Draft, ScheduledFor = null };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<PostResponse>> SetPostExpiryAsync(Guid communityId, Guid postId, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
    {
        ExpirySet.Add(expiresAt);
        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Draft)) with { ExpiresAt = expiresAt };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public ReadStatsResponse? ReadStats { get; set; }

    public HttpStatusCode RemindStatus { get; set; } = HttpStatusCode.OK;

    public Task<ApiResult<PostResponse>> ConfirmPostReadAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        Calls.Add($"confirm:{postId}");
        ConfirmedPosts.Add((communityId, postId));
        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Published)) with { ConfirmedByMe = true };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<ReadStatsResponse>> GetReadStatsAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        Task.FromResult(ReadStats is { } stats
            ? new ApiResult<ReadStatsResponse>(HttpStatusCode.OK, stats)
            : new ApiResult<ReadStatsResponse>(HttpStatusCode.Forbidden, null));

    public Task<byte[]?> DownloadReadStatsCsvAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        Calls.Add($"csv:{postId}");
        return Task.FromResult<byte[]?>("name,email\r\n"u8.ToArray());
    }

    public Task<ApiResult<ReminderResponse>> RemindPostReadersAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        Calls.Add($"remind:{postId}");
        if (RemindStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<ReminderResponse>(RemindStatus, null));
        }

        if (ReadStats is { } stats)
        {
            ReadStats = stats with { NextReminderAt = DateTimeOffset.UnixEpoch.AddDays(1) };
        }

        return Task.FromResult(new ApiResult<ReminderResponse>(HttpStatusCode.OK, new ReminderResponse(2, DateTimeOffset.UnixEpoch.AddDays(1))));
    }

    public Task<ApiResult<PostResponse>> SetPostPinnedAsync(Guid communityId, Guid postId, bool pinned, CancellationToken cancellationToken)
    {
        Calls.Add($"{(pinned ? "pin" : "unpin")}:{postId}");
        if (PinStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<PostResponse>(PinStatus, null));
        }

        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Published)) with { IsPinned = pinned };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<PostResponse>> GetPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        Task.FromResult(Find(postId) is { } post ? new ApiResult<PostResponse>(HttpStatusCode.OK, post) : new ApiResult<PostResponse>(HttpStatusCode.NotFound, null));

    public Task<ApiResult<PostResponse>> CreatePostAsync(Guid communityId, Guid channelId, CreatePostRequest request, CancellationToken cancellationToken)
    {
        CreatedPosts.Add(request);
        if (PostStatusToReturn != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<PostResponse>(PostStatusToReturn, null));
        }

        var post = SamplePost(request.Title, PostStatuses.Draft) with
        {
            CommunityId = communityId,
            ChannelId = channelId,
            BodyHtml = request.BodyHtml ?? string.Empty,
            Importance = request.Importance ?? PostImportances.Normal,
            RequiresReadConfirmation = request.RequiresReadConfirmation,
        };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.Created, post));
    }

    public Task<ApiResult<PostResponse>> UpdatePostAsync(Guid communityId, Guid postId, UpdatePostRequest request, CancellationToken cancellationToken)
    {
        UpdatedPosts.Add(request);
        var current = Find(postId) ?? SamplePost(request.Title, PostStatuses.Draft) with { Id = postId };
        var post = current with
        {
            Title = request.Title,
            BodyHtml = request.BodyHtml ?? string.Empty,
            Importance = request.Importance ?? current.Importance,
            RequiresReadConfirmation = request.RequiresReadConfirmation ?? current.RequiresReadConfirmation,
            EditedAt = current.Status == PostStatuses.Published ? DateTimeOffset.UnixEpoch : null,
        };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<PostResponse>> PublishPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        Calls.Add($"publish:{postId}");
        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Draft)) with { Status = PostStatuses.Published, PublishedAt = DateTimeOffset.UnixEpoch };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<HttpStatusCode> DeletePostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        Posts.RemoveAll(p => p.Id == postId);
        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public Task<ApiResult<PostResponse>> RemoveAttachmentAsync(Guid communityId, Guid postId, Guid attachmentId, CancellationToken cancellationToken)
    {
        var post = Find(postId) ?? SamplePost("x", PostStatuses.Draft);
        post = post with { Attachments = [.. post.Attachments.Where(a => a.Id != attachmentId)] };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<PostResponse>> RemovePostCoverAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        var post = (Find(postId) ?? SamplePost("x", PostStatuses.Draft)) with { CoverImageUrl = null };
        Store(post);
        return Task.FromResult(new ApiResult<PostResponse>(HttpStatusCode.OK, post));
    }

    public Task<ApiResult<UploadTicketResponse>> StartUploadAsync(string uploadPath, StartUploadRequest request, CancellationToken cancellationToken)
    {
        StartedUploads.Add(request);
        return Task.FromResult(new ApiResult<UploadTicketResponse>(HttpStatusCode.OK, new UploadTicketResponse(
            $"attachments/{Guid.NewGuid():N}", request.ContentType, new Uri("https://site.test/cone-uploads/x"), null, request.SizeBytes, [], DateTimeOffset.UnixEpoch)));
    }

    public Task<ApiResult<TResult>> CompleteUploadAsync<TResult>(string uploadPath, CompleteUploadRequest request, CancellationToken cancellationToken)
        where TResult : class
    {
        CompletedUploads.Add(request);
        if (CompleteUploadStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<TResult>(CompleteUploadStatus, null));
        }

        var postId = Guid.Parse(uploadPath.Split('/')[4]);
        var post = Find(postId) ?? SamplePost("x", PostStatuses.Draft) with { Id = postId };
        post = uploadPath.EndsWith("/cover", StringComparison.Ordinal)
            ? post with { CoverImageUrl = "https://site.test/cone-uploads/cover.png?sig" }
            : post with { Attachments = [.. post.Attachments, new AttachmentResponse(Guid.CreateVersion7(), request.FileName ?? "file", "text/plain", 5, "https://site.test/f?sig", FileScanStates.Clean)] };
        Store(post);
        return Task.FromResult(new ApiResult<TResult>(HttpStatusCode.OK, post as TResult));
    }

    public Task<HttpStatusCode> AbortUploadAsync(string uploadPath, AbortUploadRequest request, CancellationToken cancellationToken)
    {
        Calls.Add($"abort-upload:{request.UploadId}");
        return Task.FromResult(HttpStatusCode.NoContent);
    }

    public static PostResponse SamplePost(string title, string status, bool canEdit = true) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "Lan Pham", title, $"<p>{title} body</p>", status, "Normal",
            false, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, status == PostStatuses.Published ? DateTimeOffset.UnixEpoch : null, null, null, [], canEdit);

    public static MemberResponse SampleMember(string name, string role) =>
        new(Guid.CreateVersion7(), name, name.ToLowerInvariant().Replace(' ', '.') + "@tma.com.vn", role, null, DateTimeOffset.UnixEpoch);

    public Task<IReadOnlyList<CommunityResponse>> ListCommunitiesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CommunityResponse>>(Directory);

    public Task<ApiResult<CommunityResponse>> GetCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult(Community);

    public Task<ApiResult<CommunityResponse>> CreateCommunityAsync(CreateCommunityRequest request, CancellationToken cancellationToken)
    {
        Created = request;
        return Task.FromResult(CreateResult ?? new ApiResult<CommunityResponse>(HttpStatusCode.Created, Sample(request.Name, "Owner")));
    }

    public Task<ApiResult<CommunityResponse>> UpdateCommunityAsync(
        Guid communityId, UpdateCommunityRequest request, CancellationToken cancellationToken)
    {
        Updated = request;
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, Sample(request.Name, "Owner") with { Id = communityId }));
    }

    public Task<ApiResult<CommunityResponse>> SetCommunityArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken)
    {
        Archived = archived;
        var current = Community.Value ?? Sample("Archived", "Owner");
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, current with { IsArchived = archived }));
    }

    public Task<ApiResult<CommunityResponse>> JoinCommunityAsync(Guid communityId, CancellationToken cancellationToken)
    {
        Joined = true;
        var current = Community.Value ?? Sample("Joined", null);
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, current with { MyRole = "Member" }));
    }

    public List<ChannelResponse> Channels { get; } = [];

    public HttpStatusCode ChannelStatus { get; set; } = HttpStatusCode.OK;

    public List<Guid>? Reordered { get; private set; }

    public UpdateChannelRequest? ChannelUpdate { get; private set; }

    public Task<IReadOnlyList<ChannelResponse>> ListChannelsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ChannelResponse>>([.. Channels]);

    public Task<ApiResult<ChannelResponse>> CreateChannelAsync(Guid communityId, CreateChannelRequest request, CancellationToken cancellationToken)
    {
        if (ChannelStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<ChannelResponse>(ChannelStatus, null));
        }

        var channel = new ChannelResponse(Guid.CreateVersion7(), request.Name, false, request.MembersCanPost, Channels.Count, false);
        Channels.Add(channel);
        return Task.FromResult(new ApiResult<ChannelResponse>(HttpStatusCode.Created, channel));
    }

    public Task<ApiResult<ChannelResponse>> UpdateChannelAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, CancellationToken cancellationToken)
    {
        ChannelUpdate = request;
        var channel = Channels.Single(c => c.Id == channelId) with { Name = request.Name, MembersCanPost = request.MembersCanPost };
        return Task.FromResult(new ApiResult<ChannelResponse>(HttpStatusCode.OK, channel));
    }

    public Task<ApiResult<ChannelResponse>> SetChannelArchivedAsync(
        Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken) =>
        Task.FromResult(new ApiResult<ChannelResponse>(HttpStatusCode.OK, Channels.Single(c => c.Id == channelId) with { IsArchived = archived }));

    public Task<ApiResult<List<ChannelResponse>>> ReorderChannelsAsync(
        Guid communityId, ReorderChannelsRequest request, CancellationToken cancellationToken)
    {
        Reordered = [.. request.ChannelIds];
        List<ChannelResponse> ordered = [.. request.ChannelIds.Select((id, i) => Channels.Single(c => c.Id == id) with { SortOrder = i })];
        return Task.FromResult(new ApiResult<List<ChannelResponse>>(HttpStatusCode.OK, ordered));
    }

    public static ChannelResponse General() => new(Guid.CreateVersion7(), ChannelNames.Default, true, false, 0, false);

    public static CommunityResponse Sample(
        string name, string? role, string visibility = CommunityVisibilities.Public, bool archived = false) =>
        new(Guid.CreateVersion7(), name, name.ToLowerInvariant().Replace(' ', '-'), "About " + name, visibility, archived, role, null);
}
