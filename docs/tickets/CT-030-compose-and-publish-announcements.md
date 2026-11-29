---
id: CT-030
title: "Compose and publish announcements"
epic: EP-03
type: Story
priority: P0
points: 8
status: done
depends_on: [CT-021, CT-040, CT-005]
urs: [FR-20]
spec: [TS-8]
sprint: 3
---

# CT-030 · Compose and publish announcements

## Description

As a Moderator, I want to post announcements with a title, formatted content, a cover image and attached files.

## Acceptance criteria

- [x] Fields: title (required, ≤ 200 characters), rich text content, cover image, at most 10 attached files
- [x] Drafts are saved automatically every 10 seconds
- [x] Preview before publishing
- [x] Editing after publishing shows an "Edited" label
- [x] New posts appear on members' feeds in realtime

## Implementation notes

**Split (approved by the user on 2026-11-29)**: (1) server, (2) composer page and feed on the web, (3) realtime over SignalR.

**Part 1, server**

- `Post`: content `BodyHtml` (sanitized HTML, ADR-0006) and `BodyText` (plain text), `CoverImageKey`, `EditedAt` ("Edited" when the title, content, cover image or attachments change after publishing). Migration `PostHtmlBodyCoverAndEdits`.
- `PostService`: drafts are seen and edited by their author only; publishing needs `CreatePost` in the post's channel (honouring the "members may post" flag); archived channels take no new posts and cannot be published to (`409`); editing/deleting someone else's post needs `EditAnyPost`/`DeleteAnyPost`; at most 10 attachments.
- Api: `POST|GET /api/communities/{id}/channels/{channelId}/posts`, `GET /api/communities/{id}/posts` (whole-community feed, pinned first, newest first, paged), `GET .../posts/drafts`, `GET|PUT|DELETE .../posts/{postId}`, `POST .../posts/{postId}/publish`,
  attachment uploads `.../posts/{postId}/attachments/uploads` (+ `complete`, `abort`, keeping the original file name), `DELETE .../attachments/{id}`, cover image `.../posts/{postId}/cover/uploads`, `DELETE .../cover`.
- Importance and read confirmation left for CT-032/CT-033; pinning, scheduling and expiry for CT-031.

**Part 2, web**

- Composer `/communities/{id}/posts/new` and `/communities/{id}/posts/{postId}/edit`: choose the channel (only channels the user may post in), title, `RichTextEditor`, cover image, up to 10 attachments (multiple selection, uploaded straight to the store; a new post is saved as a draft before files are attached), preview (content sanitized by the Api), save draft, publish.
- Drafts are saved every 10 seconds when something changed and there is a title. Published posts are only saved on "Save changes" (readers never see half-finished edits), and show the "Edited" label.
- The community page has the announcement feed (`PostFeed`, "Load more" per page) and a "Write an announcement" button for people allowed to post.

**Part 3, realtime**: hub `/hubs/feed` on the Api; the web server keeps a SignalR connection per session and updates the feed when posts are published, edited or deleted (see TS-3).

**New package**: `Microsoft.AspNetCore.SignalR.Client` 10.0.15 (the web connects to the Api's hub; integration tests).

**Tests**: `PostTests` (Domain), `PostEndpointTests` (Integration: private drafts, publishing, per-channel permissions, archived channels, edited label, editing/deleting others' posts, titles, 10 attachments, cover image), `FeedHubTests` (Integration: published/updated/deleted events received, outsiders cannot subscribe, sign-in required), `PostPagesTests` (bUnit: 10-second auto-save, publishing, preview, attachments, 10-file limit, published posts only saved on click, feed, realtime). CI green at run 46219998154.

**Manual checks with `compose up`**: file and cover image upload through Caddy, the feed updating between two browsers.

## Open questions

_None._
