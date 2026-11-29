---
id: CT-080
title: "Multi-channel notification service"
epic: EP-08
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-006]
urs: [FR-60, NFR-03]
spec: [TS-11]
sprint: 3
---

# CT-080 · Multi-channel notification service

## Description

A central service that receives events (new posts, reminders, mentions...) and delivers them as desktop toasts (SignalR), email and in-app notifications.

## Acceptance criteria

- [x] Notification templates per event type, multilingual
- [ ] Realtime notifications over SignalR; several `api` replicas use the Redis backplane
- [ ] ~~The desktop app shows operating system toasts and runs in the system tray~~ moved to CT-014 (the user's decision, 2026-11-29)
- [ ] Email through the internal SMTP (Mailpit in Dev), with unsubscribe links per type
- [ ] Many small notifications are batched to avoid noise
- [x] Delivery status stored per person: pending / sent / failed / opened (in-app now; email in part 2)
- [ ] Retries and dead-lettering per CT-006
- [ ] Urgent posts (CT-033): high-priority toasts, sent even when the user muted notifications or is in quiet hours (TS-11.4)

## Implementation notes

### Decisions (the user, 2026-11-29)

- Split into three parts: (1) core pipeline + in-app, (2) email, (3) Redis backplane.
- Email by default only for what matters: Urgent and Important posts, @mentions, invitations and read reminders. Normal posts are in-app only (CT-082 lets people change this).
- Non-urgent email is batched into a digest every 15 minutes; urgent email goes out at once and is never batched.
- The desktop toast and tray criterion moves to CT-014.

### Plan, part 1 (core + in-app)

- Domain: `Notification` gains `Priority` (Normal/High) and an optional `Context` (for example the community name), and owns its `NotificationDelivery` rows (channel, status pending/sent/failed/opened, attempts, last error). Creating a notification adds a pending in-app delivery; `MarkRead` marks it opened.
- One pipeline: every `Notification` saved anywhere goes through an EF `SaveChanges` interceptor, which hands the new ids to `INotificationPush`. In the Api that sends a `notification` hub event to the user's own group (`user:{id}`) and marks the in-app delivery sent (failed on error); in the Worker it signals the Api through PostgreSQL NOTIFY (channel `cone_notifications`), like the feed signals of CT-031.
- New posts: publishing (now or scheduled) enqueues `PostNotificationJob`, which fans out in batches of 500 to the active members except the author, idempotently (a member never gets two notifications for one post). Types `post.published` / `post.important` / `post.urgent`; urgent is `High` priority, which CT-082's mute and quiet hours must let through (TS-11.4).
- Templates: one text per type in `Strings.resx` / `Strings.vi.resx`, formatted by `NotificationTexts` in `COne.Localization` so web, desktop and email share them. The in-app text is rendered by the client in its own language; email renders in the recipient's `Locale`.

### Part 1 done (2026-11-29)

- Domain: `Notification` (`Priority`, `Context`, `Deliveries`, `BypassesMute`), new `NotificationDelivery`.
- Application: `Notifications/` (`PostNotificationTypes`, `INotificationPush`, `IPostNotificationScheduler`, `INotificationRepository`, `PostNotificationJob`); `PostService` queues the fan-out after publishing.
- Infrastructure: `NotificationRepository`, `NotificationPushInterceptor`, `HangfirePostNotificationScheduler`, `PostgresNotificationPush`; the feed listener also LISTENs on `cone_notifications`; migration `AddNotificationDeliveries`.
- Api: `HubNotificationPush`; `FeedHub` puts every connection in its user's group. Worker: `PostgresNotificationPush`.
- Contracts: `NotificationEvent`, `NotificationPriorities`, `FeedHubContract.Notification`. Localization: `NotificationTexts` + 13 texts in both languages.
- Tests: `NotificationTests` (domain), `PostNotificationJobTests` (application; also checks every type has a template), `NotificationTextsTests`, `NotificationPipelineTests` (integration: push to the right user only, status sent, fan-out through the Worker bridge, urgent = high priority, retry writes nothing, deleted posts are not announced).
- Urgent (TS-11.4): urgent posts are `High` priority and `BypassesMute`; mute and quiet hours arrive with CT-082, which must let them through. The high-priority toast is CT-014.
- Known limit until part 3: with several `api` replicas, a notification is pushed only to connections on the replica that handles it; the Redis backplane fixes this.

## Open questions

_None._
