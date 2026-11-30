using COne.Application.Communities;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using COne.Localization;

namespace COne.Application.Tests.Notifications;

public sealed class PostNotificationJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    private static PostToAnnounce Post(Importance importance = Importance.Normal) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "HR", Guid.CreateVersion7(), "Holiday schedule", importance);

    private static (PostNotificationJob Job, FakeNotificationRepository Repository) Create(PostToAnnounce? post, int members)
    {
        var repository = new FakeNotificationRepository(post);
        for (var i = 0; i < members; i++)
        {
            repository.Members.Add(Guid.CreateVersion7());
        }

        return (new PostNotificationJob(repository, new FixedTimeProvider(Now)), repository);
    }

    [Fact]
    public async Task RunAsync_notifies_every_member_except_the_author_in_batches()
    {
        var post = Post();
        var (job, repository) = Create(post, PostNotificationJob.BatchSize + 20);
        repository.Members.Add(post.AuthorId);

        var written = await job.RunAsync(post.PostId, CancellationToken.None);

        written.ShouldBe(PostNotificationJob.BatchSize + 20);
        repository.Saved.Count.ShouldBe(written);
        repository.Saved.ShouldNotContain(n => n.UserId == post.AuthorId);
        repository.Batches.ShouldBe(2);
        repository.Saved.ShouldAllBe(n =>
            n.Type == PostNotificationTypes.Published && n.TargetId == post.PostId && n.Title == "Holiday schedule" && n.Context == "HR");
    }

    [Fact]
    public async Task RunAsync_twice_does_not_notify_anyone_twice()
    {
        var post = Post();
        var (job, repository) = Create(post, 3);
        await job.RunAsync(post.PostId, CancellationToken.None);

        var second = await job.RunAsync(post.PostId, CancellationToken.None);

        second.ShouldBe(0);
        repository.Saved.Count.ShouldBe(3);
    }

    [Fact]
    public async Task RunAsync_after_an_importance_change_does_not_announce_the_post_again()
    {
        var post = Post(Importance.Normal);
        var (job, repository) = Create(post, 2);
        await job.RunAsync(post.PostId, CancellationToken.None);

        var again = new PostNotificationJob(new FakeNotificationRepositoryView(repository, post with { Importance = Importance.Urgent }), new FixedTimeProvider(Now));

        (await again.RunAsync(post.PostId, CancellationToken.None)).ShouldBe(0);
    }

    [Fact]
    public async Task RunAsync_does_nothing_for_a_post_that_is_not_published()
    {
        var (job, repository) = Create(null, 3);

        (await job.RunAsync(Guid.CreateVersion7(), CancellationToken.None)).ShouldBe(0);
        repository.Saved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(Importance.Normal, PostNotificationTypes.Published, NotificationPriority.Normal)]
    [InlineData(Importance.Important, PostNotificationTypes.Important, NotificationPriority.Normal)]
    [InlineData(Importance.Urgent, PostNotificationTypes.Urgent, NotificationPriority.High)]
    public async Task RunAsync_types_the_notification_by_importance(Importance importance, string type, NotificationPriority priority)
    {
        var post = Post(importance);
        var (job, repository) = Create(post, 1);

        await job.RunAsync(post.PostId, CancellationToken.None);

        var notification = repository.Saved.ShouldHaveSingleItem();
        notification.Type.ShouldBe(type);
        notification.Priority.ShouldBe(priority);
        notification.BypassesMute.ShouldBe(importance == Importance.Urgent);
    }

    [Fact]
    public void Every_notification_type_the_server_writes_has_a_template()
    {
        string[] types =
        [
            PostNotificationTypes.Published,
            PostNotificationTypes.Important,
            PostNotificationTypes.Urgent,
            CommentService.MentionNotificationType,
            ReadService.ReminderNotificationType,
            MemberNotificationTypes.Invited,
            MemberNotificationTypes.InvitationAccepted,
            MemberNotificationTypes.InvitationDeclined,
            MemberNotificationTypes.JoinRequested,
            MemberNotificationTypes.JoinApproved,
            MemberNotificationTypes.JoinRejected,
            MemberNotificationTypes.Removed,
            COne.Application.Files.FileScanNotificationTypes.Infected,
            COne.Application.Files.FileScanNotificationTypes.InfectedAdmin,
            COne.Application.Files.FileScanNotificationTypes.ScanFailed,
            COne.Application.Moderation.ModerationNotificationTypes.ActionTaken,
            COne.Application.Moderation.ModerationNotificationTypes.Kept,
            COne.Application.Moderation.ModerationNotificationTypes.Warning,
        ];

        NotificationTexts.KnownTypes.Order().ShouldBe(types.Order());
    }

    private sealed class FakeNotificationRepository(PostToAnnounce? post) : INotificationRepository
    {
        private readonly List<Notification> _pending = [];

        public List<Guid> Members { get; } = [];

        public List<Notification> Saved { get; } = [];

        public int Batches { get; private set; }

        public Task<PostToAnnounce?> FindPublishedPostAsync(Guid postId, CancellationToken cancellationToken) =>
            Task.FromResult(post?.PostId == postId ? post : null);

        public Task<IReadOnlyList<Guid>> ListMembersToNotifyAsync(
            Guid communityId,
            Guid exceptUserId,
            IReadOnlyCollection<string> types,
            Guid targetId,
            int take,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<Guid> result = [.. Members
                .Where(id => id != exceptUserId && !Saved.Any(n => n.UserId == id && types.Contains(n.Type) && n.TargetId == targetId))
                .Order()
                .Take(take)];
            return Task.FromResult(result);
        }

        public void Add(Notification notification) => _pending.Add(notification);

        public Task SaveBatchAsync(CancellationToken cancellationToken)
        {
            Saved.AddRange(_pending);
            _pending.Clear();
            Batches++;
            return Task.CompletedTask;
        }
    }

    /// <summary>The same stored notifications, with the post as it is now.</summary>
    private sealed class FakeNotificationRepositoryView(FakeNotificationRepository inner, PostToAnnounce post) : INotificationRepository
    {
        public Task<PostToAnnounce?> FindPublishedPostAsync(Guid postId, CancellationToken cancellationToken) =>
            Task.FromResult<PostToAnnounce?>(post);

        public Task<IReadOnlyList<Guid>> ListMembersToNotifyAsync(
            Guid communityId,
            Guid exceptUserId,
            IReadOnlyCollection<string> types,
            Guid targetId,
            int take,
            DateTimeOffset now,
            CancellationToken cancellationToken) =>
            inner.ListMembersToNotifyAsync(communityId, exceptUserId, types, targetId, take, now, cancellationToken);

        public void Add(Notification notification) => inner.Add(notification);

        public Task SaveBatchAsync(CancellationToken cancellationToken) => inner.SaveBatchAsync(cancellationToken);
    }
}
