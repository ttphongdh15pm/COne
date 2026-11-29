using COne.Domain.Notifications;

namespace COne.Domain.Tests.Notifications;

public sealed class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    private static Notification Create(NotificationPriority priority = NotificationPriority.Normal, string? context = null) =>
        Notification.Create(Guid.CreateVersion7(), "post.published", "Holiday schedule", "post", Guid.CreateVersion7(), Now, priority, context);

    [Fact]
    public void Create_starts_with_a_pending_in_app_delivery()
    {
        var notification = Create();

        var delivery = notification.Deliveries.ShouldHaveSingleItem();
        delivery.Channel.ShouldBe(NotificationChannel.InApp);
        delivery.Status.ShouldBe(DeliveryStatus.Pending);
        delivery.NotificationId.ShouldBe(notification.Id);
        delivery.Attempts.ShouldBe(0);
    }

    [Fact]
    public void Create_truncates_long_titles_and_contexts()
    {
        var notification = Notification.Create(
            Guid.CreateVersion7(), "post.published", new string('a', 400), null, null, Now, context: new string('b', 300));

        notification.Title.Length.ShouldBe(Notification.MaxTitleLength);
        notification.Title.ShouldEndWith("…");
        notification.Context.ShouldNotBeNull().Length.ShouldBe(Notification.MaxContextLength);
    }

    [Fact]
    public void Create_treats_a_blank_context_as_none()
    {
        Create(context: "   ").Context.ShouldBeNull();
    }

    [Fact]
    public void Create_rejects_an_unknown_priority()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Create((NotificationPriority)7));
    }

    [Theory]
    [InlineData(NotificationPriority.Normal, false)]
    [InlineData(NotificationPriority.High, true)]
    public void BypassesMute_only_for_high_priority(NotificationPriority priority, bool bypasses)
    {
        // TS-11.4: urgent posts get through mute and quiet hours.
        Create(priority).BypassesMute.ShouldBe(bypasses);
    }

    [Fact]
    public void AddDelivery_adds_a_channel_once()
    {
        var notification = Create();

        var first = notification.AddDelivery(NotificationChannel.Email, Now);
        var second = notification.AddDelivery(NotificationChannel.Email, Now);

        second.ShouldBeSameAs(first);
        notification.Deliveries.Count.ShouldBe(2);
    }

    [Fact]
    public void MarkRead_marks_the_in_app_delivery_opened()
    {
        var notification = Create();

        notification.MarkRead(Now.AddMinutes(1));

        notification.ReadAt.ShouldBe(Now.AddMinutes(1));
        notification.Delivery(NotificationChannel.InApp).ShouldNotBeNull().Status.ShouldBe(DeliveryStatus.Opened);
    }

    [Fact]
    public void MarkFailed_keeps_a_short_error_and_counts_the_attempt()
    {
        var delivery = Create().Deliveries[0];

        delivery.MarkFailed(new string('x', 900), Now);

        delivery.Status.ShouldBe(DeliveryStatus.Failed);
        delivery.Attempts.ShouldBe(1);
        delivery.LastError.ShouldNotBeNull().Length.ShouldBe(NotificationDelivery.MaxErrorLength);
    }

    [Fact]
    public void MarkSent_after_a_failure_clears_the_error()
    {
        var delivery = Create().Deliveries[0];
        delivery.MarkFailed("smtp down", Now);

        delivery.MarkSent(Now.AddMinutes(5));

        delivery.Status.ShouldBe(DeliveryStatus.Sent);
        delivery.Attempts.ShouldBe(2);
        delivery.LastError.ShouldBeNull();
    }

    [Fact]
    public void MarkSent_does_not_undo_opened()
    {
        var notification = Create();
        notification.MarkRead(Now);

        notification.Deliveries[0].MarkSent(Now.AddSeconds(1));

        notification.Deliveries[0].Status.ShouldBe(DeliveryStatus.Opened);
    }

    [Fact]
    public void MarkSkipped_ends_a_waiting_delivery_but_not_an_opened_one()
    {
        var notification = Create();
        var email = notification.AddDelivery(NotificationChannel.Email, Now);

        email.MarkSkipped(Now);
        notification.MarkRead(Now);
        notification.Deliveries[0].MarkSkipped(Now);

        email.Status.ShouldBe(DeliveryStatus.Skipped);
        notification.Deliveries[0].Status.ShouldBe(DeliveryStatus.Opened);
    }

    [Fact]
    public void IsExhausted_after_the_maximum_failed_attempts()
    {
        var delivery = Create().AddDelivery(NotificationChannel.Email, Now);
        delivery.MarkFailed("smtp down", Now);
        delivery.IsExhausted(2).ShouldBeFalse();

        delivery.MarkFailed("smtp down", Now);

        delivery.IsExhausted(2).ShouldBeTrue();
    }

    [Fact]
    public void OptOut_Create_rejects_an_unknown_channel_and_a_blank_type()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => NotificationOptOut.Create(Guid.CreateVersion7(), "post.important", (NotificationChannel)9, Now));
        Should.Throw<ArgumentException>(() => NotificationOptOut.Create(Guid.CreateVersion7(), " ", NotificationChannel.Email, Now));
    }
}
