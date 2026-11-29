---
id: CT-034
title: "Filter important announcements"
epic: EP-03
type: Story
priority: P1
points: 3
status: done
depends_on: [CT-033]
urs: [FR-27]
spec: []
sprint: 7
---

# CT-034 · Filter important announcements

## Acceptance criteria

- [x] An "Important" filter on each community's feed. There is no home feed yet: **moved to CT-035** (settled by the user on 2026-11-29)
- [x] A badge counting unread Important/Urgent posts

## Implementation notes

- Settled by the user (2026-11-29): build the per-community feed; the home feed split off as CT-035. "Unread" = **not opened** (or "I have read this" not pressed).
- **Changes how CT-032 counts "viewed"**: the feed no longer records views. A view is recorded when the post page is opened (`POST .../posts/{id}/view`, called by the detail page) or when "I have read this" is pressed. CT-032's "Viewed" statistic uses the same meaning.
- **Api**: `GET .../posts?important=true` (also on the channel feed) returns only Important/Urgent posts; `GET .../posts/important/unread` returns `{ count }`: published, unexpired Important/Urgent posts by someone else that the user has not opened.
- **Web**: the detail page `/communities/{cid}/posts/{pid}` (the full post, "I have read this" button, edit). Feed cards shorten the body; the title and "Read more" lead to the post page. The community page has an "All / Important" button group (`aria-pressed`) and a red badge counting unread posts.
- No migration needed.
- Main files: `Application/Posts/{ReadService,PostService,IPostRepository,IPostReadRepository}.cs`, `Infrastructure/.../{PostRepository,PostReadRepository}.cs`, `Api/Endpoints/PostEndpoints.cs`, `Web/Components/Pages/Posts/PostDetail.razor`, `Web/Components/Posts/{PostCard,PostFeed}.razor`, `Web/Components/Pages/Communities/CommunityDetail.razor`.
- Tests: `PostImportanceTests` (Api), `PostPagesTests` (bUnit).

## Open questions

_None._
