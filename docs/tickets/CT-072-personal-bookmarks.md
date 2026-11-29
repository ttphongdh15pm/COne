---
id: CT-072
title: "Personal bookmarks for important posts"
epic: EP-07
type: Story
priority: P1
points: 5
status: done
depends_on: [CT-030]
urs: [FR-55]
spec: []
sprint: 7
---

# CT-072 · Personal bookmarks for important posts

## Acceptance criteria

- [x] A "Save" button on announcements. Events and documents do not exist yet: their tickets add the button (criterion added to CT-050 and CT-060); the data model already has the `Event` and `Document` types
- [x] A "Saved" page listing them by type, with search
- [x] Bookmarks are private; nobody else sees them

## Implementation notes

- **Model**: new table `bookmarks` (migration `AddBookmarks`): user, target type (`Post`/`Event`/`Document`), target id, community, time; unique per user and target; deleting the user or the community deletes the bookmarks.
- **Saving**: `PUT`/`DELETE .../posts/{id}/bookmark` (needs `ReadPosts`); saving twice keeps one bookmark; drafts cannot be saved (404). `PostResponse.SavedByMe` marks saved posts in the feed and on the post page.
- **Saved page** `/saved`: `GET /api/me/bookmarks?type=&search=&page=` returns only the user's own bookmarks, newest first, grouped by type on the page, with a title search (case-insensitive) and "Load more". An item disappears when the post is deleted, unpublished or the user is no longer an active member of its community (the bookmark is kept, so it returns if they rejoin).
- **Private**: nothing exposes other people's bookmarks; there is no count of how many people saved a post.
- Main files: `Domain/Bookmarks/Bookmark.cs`, `Application/Bookmarks/*`, `Infrastructure/Persistence/{Configurations/BookmarkConfiguration,Repositories/BookmarkRepository}.cs`, `Api/Endpoints/BookmarkEndpoints.cs`, `Web/Components/Pages/Saved.razor`, `Web/Components/Posts/PostCard.razor`.
- Tests: `PostTests` (domain), `BookmarkEndpointTests` (Api), `SavedPageTests` (bUnit).

## Open questions

_None._
