---
id: CT-070
title: "Threaded comments and @mentions"
epic: EP-07
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-030, CT-042]
urs: [FR-50]
spec: []
sprint: 6
---

# CT-070 · Threaded comments and @mentions

## Acceptance criteria

- [x] Comments with one level of replies (threads)
- [x] @mention suggests community members; the person mentioned is notified
- [x] Edit/delete your own comments; Moderators can delete any comment
- [x] The author can turn comments off for a post
- [x] New comments appear in realtime

## Implementation notes

- **One-level threads**: a reply to a reply is attached to the top-level comment (domain `Comment.Create`). Deleting a top-level comment that still has replies leaves a "This comment was deleted" placeholder.
- **Content**: HTML sanitized with the `Comment` profile (CT-042); column `body_markdown` renamed to `body_html` (the table had no data). Link previews under each comment.
- **@mention**: typing `@` in the comment box suggests members (JS `cone-mention.js` asks the Blazor component, which calls the Api `members?search=`; the browser never calls the Api). Stored as `<span class="mention" data-user-id="…">@Name</span>`. The server keeps only mentions of active members and rewrites the real name (cannot be faked); mentions of outsiders become plain text. Mentioned people get an in-app notification (`notifications`, type `comment.mention`; the bell comes in CT-081); you do not notify yourself; editing a comment only notifies newly mentioned people.
- **Permissions**: writing/editing needs `Comment` (Member and above, not Guest); only the author edits; the author or `DeleteAnyComment` (Moderator, Owner) deletes (soft delete).
- **Turning comments off**: the author (or anyone with `EditAnyPost`) toggles it; existing comments stay visible; creating returns 409.
- **Realtime**: the `Comments` event on hub `/hubs/feed`; the post page reloads its comments; the feed ignores this event.
- Endpoints: `GET/POST .../posts/{id}/comments`, `PUT/DELETE .../comments/{commentId}`, `PUT .../comments/settings`.
- Migration: `CommentsHtmlAndToggle` (column rename, adds `comments.edited_at`, `posts.comments_disabled`).
- Main files: `Domain/Posts/{Comment,Post}.cs`, `Application/Posts/{CommentService,ICommentRepository}.cs`, `Infrastructure/.../CommentRepository.cs`, `Infrastructure/Content/HtmlRichText.cs`, `Api/Endpoints/CommentEndpoints.cs`, `Api/Realtime/FeedHub.cs`, `Web/Components/Posts/CommentSection.razor`, `Web/Components/RichText/RichTextEditor.razor`, `wwwroot/js/cone-mention.js`.
- Tests: `CommentEndpointTests` (Api, realtime included), `PostTests` (domain), `HtmlRichTextTests` (mentions), `CommentSectionTests` (bUnit).
- Remaining manual checks (JS in a browser): `@` suggestions appear in the right place, picking with Enter/arrow keys, the mention is inserted at the caret.

## Open questions

_None._
