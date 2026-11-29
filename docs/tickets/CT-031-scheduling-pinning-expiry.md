---
id: CT-031
title: "Scheduled publishing, pinning, expiry date"
epic: EP-03
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-030, CT-006]
urs: [FR-21]
spec: [TS-3, TS-10]
sprint: 4
---

# CT-031 · Scheduled publishing, pinning, expiry date

## Acceptance criteria

- [x] Choose a future publishing date and time; the post is "Scheduled"
- [x] Edit or cancel a scheduled post before its time
- [x] Pin at most 3 posts per channel; pinned posts always come first
- [x] On the expiry date the post leaves the feed but can still be found in the archive

## Implementation notes

**Design (2026-11-29)**

- `Post`: `Schedule`/`Unschedule` (Draft ↔ Scheduled, the publishing time must be in the future), `PublishScheduled` (keeps the scheduled time as the publishing time), `SetExpiry`, `Pin`/`Unpin`. No schema change (the columns exist since CT-004).
- Scheduling: the Worker's recurring job `publish-due-posts` runs every minute (`Cron.Minutely`) and publishes posts whose time has come (index `ix_posts_scheduled`). The Worker tells the Api through PostgreSQL `NOTIFY cone_feed`; the Api `LISTEN`s and pushes the event to the hub, so scheduled posts also appear on the feed right away.
- Permissions: scheduling needs `SchedulePost` (Owner, Moderator) and `CreatePost` in the channel; only the author schedules, moves or unschedules. Pinning needs `PinPost`; at most 3 pinned posts per channel (`409`). Expiry: whoever may edit the post may set it.
- Expiry: the feed leaves out posts whose `expires_at` has passed; `GET /api/communities/{id}/posts/archive` lists expired posts; opening a post by id still works. (Full-text search comes with the search tickets.)
- Api: `POST .../posts/{id}/schedule`, `/unschedule`, `PUT .../posts/{id}/expiry`, `POST .../posts/{id}/pin`, `/unpin`, `GET .../posts/archive`; `PostResponse` gains `ScheduledFor`, `ExpiresAt`.
- Web: the composer has a "Publishing time and expiry date" section (in the user's time zone); a "Publish now" button for scheduled posts; pin/unpin on the feed (Owner/Moderator), a pin icon; the archive page; the list "Your drafts and scheduled announcements" on the community page.

**Tests**: `PostTests` (Domain), `PostSchedulingTests` (Integration: a scheduled post waits and then publishes itself; editing, moving, cancelling before its time; Members cannot schedule; 3 pinned posts and their order; expired posts leave the feed and enter the archive; the Worker notifies SignalR clients through PostgreSQL), `PostPagesTests` (bUnit). CI green at run 46222078321.

## Open questions

_None._
