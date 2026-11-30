---
id: CT-100
title: "Content moderation and abuse reports"
epic: EP-10
type: Story
priority: P0
points: 5
status: in-progress
depends_on: [CT-070]
urs: [FR-80]
spec: []
sprint: 7
---

# CT-100 · Content moderation and abuse reports

## Acceptance criteria

- [ ] Members report a post/comment with a reason
- [ ] Moderators have a report queue: keep, hide, delete, warn the author
- [ ] The reporter is notified of the outcome

## Implementation notes

### Decisions (the user, 2026-11-30)

- **Hide:** a hidden post or comment is seen only by its author and the moderators, labelled "Hidden by a moderator"; moderators can unhide it.
- **Warn:** the moderator writes a short message (at most 200 characters); the author gets it as a notification and by email, with the content's title.
- **Reasons:** a fixed list (Spam, Harassment, Inappropriate, Misinformation, Other) plus an optional note, required for Other.
- **Outcome for the reporter:** only "a moderator took action" or "no rule was broken", never which action. The author never learns who reported.

### Plan (waiting for the user's approval: about 30 files)

- **Domain** (`Domain/Moderation`): `ContentReport` (`content_reports`: community, target type post/comment, target id, post id, reporter, reason, note, status open/resolved, outcome, resolved by/at). One open report per reporter and target; people cannot report their own content. `Post` and `Comment` gain `HiddenAt` / `HiddenBy` with `Hide` / `Unhide`.
- **Application** (`Moderation/ModerationService`): report (permission `ReportContent`); the queue, one entry per reported item with its reasons and count (permission `HandleReports`); resolve an item with **keep / hide / delete**, optionally with a **warning** to the author, closing all its open reports at once; unhide. Deleting reuses the existing soft delete of posts and comments.
- **Visibility:** feeds, post detail, Saved, the unread-important count and comment lists leave hidden items out, except for their author and people with `HandleReports`.
- **Notifications** (CT-080 pipeline): `report.resolved.action` / `report.resolved.kept` to every reporter (in-app), `moderation.warning` to the author (in-app and email). Texts in both languages.
- **Api:** `POST .../posts/{id}/reports`, `POST .../posts/{postId}/comments/{id}/reports`, `GET /api/communities/{id}/reports`, `POST .../reports/resolve`, `POST .../posts/{id}/unhide`, `POST .../comments/{id}/unhide`. Responses gain `IsHidden`.
- **Web:** a "Report" menu entry on post cards and comments with a reason dialog; a "Reports" page for moderators (link and open count on the community page) with the four actions and a warning text box; the "Hidden by a moderator" label and an Unhide button.
- **Tests:** domain rules; service tests for each action, permissions, duplicates, own content; integration tests for report → queue → each action → reporter and author notifications, and hidden items invisible to other members; bUnit tests for the dialog, the queue page and the label.
- **Not in this ticket:** a notification to moderators for each new report (the queue shows an open count instead); repeated-offender tracking; the audit log entry (CT-102).

## Open questions

_None._
