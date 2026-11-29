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
- [x] Realtime notifications over SignalR; several `api` replicas use the Redis backplane (Valkey, ADR-0007)
- [ ] ~~The desktop app shows operating system toasts and runs in the system tray~~ moved to CT-014 (the user's decision, 2026-11-29)
- [x] Email through the internal SMTP (Mailpit in Dev), with unsubscribe links per type
- [x] Many small notifications are batched to avoid noise (15-minute email digest)
- [x] Delivery status stored per person: pending / sent / failed / opened (in-app and email; `skipped` when unsubscribed)
- [x] Retries and dead-lettering per CT-006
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

### Part 2 done (2026-11-29)

- Email goes through MailKit (`SmtpEmailSender`, new package MailKit 4.18.2: MIT, maintained, the standard .NET SMTP client) to `Email:Host`; off when unset. Compose: `SMTP_*` in `.env`, Mailpit in `compose.dev.yaml`; runbook section 4.
- The interceptor adds the email delivery for the types the user chose (`NotificationEmailPolicy`) and queues urgent ones at once (`HangfireNotificationEmailScheduler`). `NotificationEmailJob`: `SendNowAsync` (urgent, one email), `QueueDigestsAsync` (recurring every 15 minutes, also requeues stuck urgent email), `SendDigestAsync` (one email per person, at most 50 items).
- Retries and dead letter: a refused send marks the deliveries failed and throws; Hangfire retries after 1, 5, 15 minutes; after 4 attempts the delivery stays failed and the failed job alerts (EventId 6001).
- Texts: `NotificationEmailComposer` in the recipient's language, HTML (encoded) and plain text, links to the web app, unsubscribe link per type plus the `List-Unsubscribe` header when the email has one type. Urgent email has no unsubscribe link and says so (TS-11.4).
- Unsubscribe: `notification_opt_outs` (migration `AddNotificationOptOuts`), `EmailSubscriptionService`, `GET /api/me/email-subscriptions`, `PUT`/`DELETE /api/me/email-subscriptions/{type}`, web page `/notifications/email?type=…` that asks before stopping.
- Tests: domain (skipped, exhausted, opt-out), `NotificationEmailJobTests` (digest, urgent apart, unsubscribed skipped, urgent sent anyway, deactivated skipped, failure throws, attempt limit, no double send, queueing, policy), `NotificationTextsTests` (type names), `SmtpEmailSenderTests` (real Mailpit container: delivery, both bodies, List-Unsubscribe header, unreachable server), `NotificationPipelineTests` (urgent emailed at once in Vietnamese with the post link, normal post not emailed, invitation in the digest with its unsubscribe link, unsubscribe endpoints, urgent cannot be stopped, sign-in required), `EmailSubscriptionPageTests` (bUnit).
- By hand with `compose up`: an urgent post arrives in Mailpit within a minute; a mention arrives in the next digest; the unsubscribe link opens the page and stops that type.

### Part 3 done (2026-11-30)

- `cache` service: Valkey 8.1 (BSD fork of Redis; the spec's `redis:7` is no longer BSD after 7.2), password from `deploy/secrets/cache_password` (both init-secrets scripts), no persistence. ADR-0007; TS-3 and TS-11 updated; runbook section 5.
- Api: `Microsoft.AspNetCore.SignalR.StackExchangeRedis` 10.0.15 (the backplane Microsoft ships for SignalR) when `Realtime:Redis` is set (`RealtimeBackplane`), channel prefix `cone`, `abortConnect=false`.
- `PostgresFeedListener`: with the backplane on, only the replica holding the advisory lock forwards Worker signals, so clients get each event once.
- Web hub client: WebSockets with `SkipNegotiation`, so no sticky sessions are needed for the api. The desktop client must do the same (noted in CT-014).
- Tests: `BackplaneTests` (two Api replicas, one database, a real Valkey container: a notification saved on one replica reaches a user on the other, a feed event too, a Worker notification arrives exactly once), `RealtimeBackplaneTests`.
- By hand: `docker compose up -d --scale api=2`, then two browsers.

## Open questions

_None._
