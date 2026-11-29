---
id: CT-032
title: "Read confirmation and reader statistics"
epic: EP-03
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-030]
urs: [FR-23]
spec: []
sprint: 4
---

# CT-032 · Read confirmation and reader statistics

## Acceptance criteria

- [x] The author turns on "Ask readers to confirm they have read it"
- [x] Members see an "I have read this" button; once pressed it cannot be pressed again
- [x] The author sees: how many viewed, how many confirmed, the list of people who have not confirmed
- [x] Remind those who have not confirmed (at most once every 24h)
- [x] Export the list to CSV

## Implementation notes

- **Views**: whenever the feed or the post page returned a published post, the Api recorded `post_reads.viewed_at` (first time only, `ON CONFLICT DO NOTHING`); authors are not counted for their own posts. (Changed in CT-034: a view is recorded only when the post is opened.)
- **Confirmation**: `POST .../posts/{id}/confirm` (permission `ConfirmRead`). Pressing again changes nothing (200); a post without the option returns 409. The option is set when creating or editing (`RequiresReadConfirmation`).
- **Statistics**: `GET .../posts/{id}/reads` for the author or people with `ViewReadStatsAny`; others get 403. "Members who should read it" = active members except the author.
- **Reminders**: `POST .../posts/{id}/remind` creates in-app notifications (`post.read.reminder`) for people who have not confirmed; the reminder time is stored in `posts.read_reminder_sent_at`; within 24 hours it returns 409 with `nextReminderAt`.
- **CSV**: `GET .../posts/{id}/reads.csv`, UTF-8 with BOM (so Excel shows Vietnamese), UTC ISO 8601 times, formula injection blocked (values starting with `= + - @` get a leading `'`).
- **Web**: a "Ask readers to confirm" checkbox in the composer; the "I have read this" button/confirmed label on the post card; the page `/communities/{cid}/posts/{pid}/reads` with figures, the list of people who have not confirmed, the remind button and CSV export.
- Migration: `AddPostReadReminder`.
- Main files: `Domain/Posts/Post.cs`, `Application/Posts/ReadService.cs`, `Infrastructure/Persistence/Repositories/PostReadRepository.cs`, `Api/Endpoints/{PostEndpoints,ReadStatsCsv}.cs`, `Web/Components/Pages/Posts/PostReads.razor`, `Web/Components/Posts/{PostCard,PostFeed}.razor`, `wwwroot/js/cone-download.js`.
- Tests: `PostTests` (domain), `PostReadTests` (Api), `PostPagesTests` (bUnit).
- Reminder notifications are only stored in the `notifications` table for now; the notification bell belongs to the in-app notifications ticket.

## Open questions

_None._
