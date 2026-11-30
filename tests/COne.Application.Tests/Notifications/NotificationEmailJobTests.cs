using System.Linq.Expressions;
using COne.Application.Jobs;
using COne.Application.Notifications;
using COne.Domain.Notifications;
using COne.Localization;

namespace COne.Application.Tests.Notifications;

public sealed class NotificationEmailJobTests
{
    private const string CommentServiceMention = COne.Application.Posts.CommentService.MentionNotificationType;

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    private readonly FakeEmailRepository _repository = new();
    private readonly FakeSender _sender = new();
    private readonly FakeJobs _jobs = new();
    private readonly EmailRecipient _recipient = new(Guid.CreateVersion7(), "an@tma.com.vn", "An", "vi", IsActive: true);

    public NotificationEmailJobTests() => _repository.Recipients.Add(_recipient);

    private NotificationEmailJob Job() => new(_repository, new FakeComposer(), _sender, _jobs, new FixedTimeProvider(Now));

    private Notification Add(string type, NotificationPriority priority = NotificationPriority.Normal)
    {
        var notification = Notification.Create(_recipient.UserId, type, "Holiday schedule", "post", Guid.CreateVersion7(), Now, priority, "HR");
        notification.AddDelivery(NotificationChannel.Email, Now);
        _repository.Notifications.Add(notification);
        return notification;
    }

    private static DeliveryStatus Email(Notification notification) =>
        notification.Delivery(NotificationChannel.Email).ShouldNotBeNull().Status;

    [Fact]
    public async Task SendDigestAsync_sends_one_email_for_all_waiting_notifications()
    {
        var first = Add(PostNotificationTypes.Important);
        var second = Add(CommentServiceMention);

        await Job().SendDigestAsync(_recipient.UserId, CancellationToken.None);

        var message = _sender.Sent.ShouldHaveSingleItem();
        message.To.ShouldBe("an@tma.com.vn");
        message.Subject.ShouldBe("2");
        Email(first).ShouldBe(DeliveryStatus.Sent);
        Email(second).ShouldBe(DeliveryStatus.Sent);
    }

    [Fact]
    public async Task SendDigestAsync_leaves_urgent_notifications_to_the_immediate_job()
    {
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);

        await Job().SendDigestAsync(_recipient.UserId, CancellationToken.None);

        _sender.Sent.ShouldBeEmpty();
        Email(urgent).ShouldBe(DeliveryStatus.Pending);
    }

    [Fact]
    public async Task SendDigestAsync_skips_unsubscribed_types()
    {
        var important = Add(PostNotificationTypes.Important);
        var mention = Add(CommentServiceMention);
        _repository.OptOuts.Add(PostNotificationTypes.Important);

        await Job().SendDigestAsync(_recipient.UserId, CancellationToken.None);

        Email(important).ShouldBe(DeliveryStatus.Skipped);
        Email(mention).ShouldBe(DeliveryStatus.Sent);
        _sender.Sent.ShouldHaveSingleItem().Subject.ShouldBe("1");
    }

    [Fact]
    public async Task SendNowAsync_sends_urgent_email_even_when_unsubscribed()
    {
        // TS-11.4: urgent posts always get through.
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);
        _repository.OptOuts.Add(PostNotificationTypes.Urgent);

        await Job().SendNowAsync(urgent.Id, CancellationToken.None);

        Email(urgent).ShouldBe(DeliveryStatus.Sent);
        _sender.Sent.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task SendNowAsync_sends_nothing_when_another_job_holds_the_delivery()
    {
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);
        _repository.ClaimedElsewhere.Add(urgent.Delivery(NotificationChannel.Email).ShouldNotBeNull().Id);

        await Job().SendNowAsync(urgent.Id, CancellationToken.None);

        _sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task SendDigestAsync_skips_deleted_posts_and_communities_the_person_left()
    {
        var deleted = Add(PostNotificationTypes.Important);
        var current = Add(CommentServiceMention);
        _repository.Outdated.Add(deleted.Id);

        await Job().SendDigestAsync(_recipient.UserId, CancellationToken.None);

        Email(deleted).ShouldBe(DeliveryStatus.Skipped);
        Email(current).ShouldBe(DeliveryStatus.Sent);
        _sender.Sent.ShouldHaveSingleItem().Subject.ShouldBe("1");
    }

    [Fact]
    public async Task SendDigestAsync_puts_at_most_fifty_notifications_in_one_email()
    {
        for (var i = 0; i < NotificationEmailJob.DigestSize + 5; i++)
        {
            Add(PostNotificationTypes.Important);
        }

        await Job().SendDigestAsync(_recipient.UserId, CancellationToken.None);

        _sender.Sent.ShouldHaveSingleItem().Subject.ShouldBe("50");
        _repository.Notifications.Count(n => Email(n) == DeliveryStatus.Pending).ShouldBe(5);
    }

    [Fact]
    public async Task SendNowAsync_skips_deactivated_accounts()
    {
        _repository.Recipients[0] = _recipient with { IsActive = false };
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);

        await Job().SendNowAsync(urgent.Id, CancellationToken.None);

        Email(urgent).ShouldBe(DeliveryStatus.Skipped);
        _sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_refused_send_marks_the_delivery_failed_and_throws_so_hangfire_retries()
    {
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);
        _sender.Fail = true;

        await Should.ThrowAsync<IOException>(() => Job().SendNowAsync(urgent.Id, CancellationToken.None));

        var delivery = urgent.Delivery(NotificationChannel.Email).ShouldNotBeNull();
        delivery.Status.ShouldBe(DeliveryStatus.Failed);
        delivery.Attempts.ShouldBe(1);
        delivery.LastError.ShouldBe(nameof(IOException));
    }

    [Fact]
    public async Task SendNowAsync_stops_after_the_maximum_attempts()
    {
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);
        _sender.Fail = true;
        for (var i = 0; i < NotificationEmailPolicy.MaxAttempts; i++)
        {
            await Should.ThrowAsync<IOException>(() => Job().SendNowAsync(urgent.Id, CancellationToken.None));
        }

        _sender.Fail = false;
        await Job().SendNowAsync(urgent.Id, CancellationToken.None);

        _sender.Sent.ShouldBeEmpty();
        urgent.Delivery(NotificationChannel.Email).ShouldNotBeNull().IsExhausted(NotificationEmailPolicy.MaxAttempts).ShouldBeTrue();
    }

    [Fact]
    public async Task SendNowAsync_does_not_send_twice()
    {
        var urgent = Add(PostNotificationTypes.Urgent, NotificationPriority.High);

        await Job().SendNowAsync(urgent.Id, CancellationToken.None);
        await Job().SendNowAsync(urgent.Id, CancellationToken.None);

        _sender.Sent.Count.ShouldBe(1);
    }

    [Fact]
    public async Task QueueDigestsAsync_queues_one_job_per_user_and_stuck_urgent_email()
    {
        Add(PostNotificationTypes.Important);
        Add(CommentServiceMention);
        _repository.StaleImmediate.Add(Guid.CreateVersion7());

        var queued = await Job().QueueDigestsAsync(CancellationToken.None);

        queued.ShouldBe(2);
        _jobs.Queued.Count(j => j.Contains(nameof(NotificationEmailJob.SendDigestAsync), StringComparison.Ordinal)).ShouldBe(1);
        _jobs.Queued.Count(j => j.Contains(nameof(NotificationEmailJob.SendNowAsync), StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public void Policy_sends_the_types_the_user_chose_and_never_lets_urgent_be_stopped()
    {
        NotificationEmailPolicy.SendsEmail(PostNotificationTypes.Published).ShouldBeFalse();
        NotificationEmailPolicy.SendsEmail(PostNotificationTypes.Important).ShouldBeTrue();
        NotificationEmailPolicy.SendsEmail(PostNotificationTypes.Urgent).ShouldBeTrue();
        NotificationEmailPolicy.CanUnsubscribe(PostNotificationTypes.Urgent).ShouldBeFalse();
        NotificationEmailPolicy.CanUnsubscribe(CommentServiceMention).ShouldBeTrue();

        // CT-104: admins cannot stop security alerts; uploaders can stop theirs.
        NotificationEmailPolicy.CanUnsubscribe(COne.Application.Files.FileScanNotificationTypes.InfectedAdmin).ShouldBeFalse();
        NotificationEmailPolicy.CanUnsubscribe(COne.Application.Files.FileScanNotificationTypes.ScanFailed).ShouldBeFalse();
        NotificationEmailPolicy.CanUnsubscribe(COne.Application.Files.FileScanNotificationTypes.Infected).ShouldBeTrue();
        NotificationEmailPolicy.CanUnsubscribe(COne.Application.Moderation.ModerationNotificationTypes.Warning).ShouldBeFalse();

        // Every email type has a display name for the email footer and the unsubscribe page.
        NotificationTexts.NamedTypes.Order().ShouldBe(NotificationEmailPolicy.Types.Order());
    }

    private sealed class FakeComposer : INotificationEmailComposer
    {
        public Task<EmailMessage> ComposeAsync(EmailRecipient recipient, IReadOnlyList<Notification> notifications, CancellationToken cancellationToken) =>
            Task.FromResult(new EmailMessage(recipient.Email, recipient.DisplayName, notifications.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), "<p/>", "-", null));
    }

    private sealed class FakeSender : IEmailSender
    {
        public bool Fail { get; set; }

        public List<EmailMessage> Sent { get; } = [];

        public bool IsEnabled => true;

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (Fail)
            {
                throw new IOException("SMTP refused");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeJobs : IBackgroundJobs
    {
        public List<string> Queued { get; } = [];

        public string Enqueue<TJob>(Expression<Func<TJob, Task>> job)
        {
            Queued.Add(job.ToString());
            return Guid.NewGuid().ToString();
        }

        public string Schedule<TJob>(Expression<Func<TJob, Task>> job, DateTimeOffset at) => Enqueue(job);

        public bool Cancel(string jobId) => true;
    }

    private sealed class FakeEmailRepository : INotificationEmailRepository
    {
        public List<Notification> Notifications { get; } = [];

        public List<EmailRecipient> Recipients { get; } = [];

        public HashSet<string> OptOuts { get; } = [];

        public List<Guid> StaleImmediate { get; } = [];

        /// <summary>Deliveries another job holds right now.</summary>
        public HashSet<Guid> ClaimedElsewhere { get; } = [];

        public HashSet<Guid> Outdated { get; } = [];

        private readonly Dictionary<Guid, int> _claims = [];

        private static bool Waiting(Notification n, int maxAttempts) =>
            n.Delivery(NotificationChannel.Email) is { } d
            && (d.Status == DeliveryStatus.Pending || (d.Status == DeliveryStatus.Failed && d.Attempts < maxAttempts));

        public Task<Notification?> FindAsync(Guid notificationId, CancellationToken cancellationToken) =>
            Task.FromResult(Notifications.Find(n => n.Id == notificationId));

        public Task<IReadOnlyList<Notification>> ListToSendAsync(
            Guid userId, bool immediate, int maxAttempts, DateTimeOffset staleBefore, int take, CancellationToken cancellationToken)
        {
            var priority = immediate ? NotificationPriority.High : NotificationPriority.Normal;
            IReadOnlyList<Notification> result = [.. Notifications.Where(n => n.UserId == userId && n.Priority == priority && Waiting(n, maxAttempts)).Take(take)];
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<Guid>> ListDigestUsersAsync(DateTimeOffset staleBefore, int take, CancellationToken cancellationToken)
        {
            IReadOnlyList<Guid> result = [.. Notifications
                .Where(n => n.Priority == NotificationPriority.Normal && n.Delivery(NotificationChannel.Email)?.Status == DeliveryStatus.Pending)
                .Select(n => n.UserId)
                .Distinct()];
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<Guid>> ListStaleImmediateAsync(
            DateTimeOffset createdBefore, DateTimeOffset staleBefore, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>(StaleImmediate);

        // A claim holds until the job records an outcome (the attempt count changes), like the real status column.
        public Task<bool> TryClaimAsync(
            Guid deliveryId, int maxAttempts, DateTimeOffset staleBefore, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var notification = Notifications.Find(n => n.Delivery(NotificationChannel.Email)?.Id == deliveryId);
            if (notification?.Delivery(NotificationChannel.Email) is not { } delivery
                || ClaimedElsewhere.Contains(deliveryId)
                || !Waiting(notification, maxAttempts)
                || (_claims.TryGetValue(deliveryId, out var attempts) && attempts == delivery.Attempts))
            {
                return Task.FromResult(false);
            }

            _claims[deliveryId] = delivery.Attempts;
            return Task.FromResult(true);
        }

        public Task<IReadOnlySet<Guid>> ListOutdatedAsync(
            Guid userId, IReadOnlyList<Notification> notifications, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<Guid>>(Outdated);

        public Task<EmailRecipient?> FindRecipientAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Recipients.Find(r => r.UserId == userId));

        public Task<IReadOnlySet<string>> ListEmailOptOutsAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(OptOuts);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
