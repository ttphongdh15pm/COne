---
id: CT-035
title: "Home feed across communities"
epic: EP-03
type: Story
priority: P1
points: 3
status: review
depends_on: [CT-034]
urs: [FR-27]
spec: []
sprint: 7
---

# CT-035 · Home feed across communities

## Description

As a member, I want the home page to show the announcements of every community I belong to, so that I do not have to open each community. Split from CT-034 (the user chose to build the per-community feed first, on 2026-11-29).

## Acceptance criteria

- [x] The home page shows published, unexpired posts from every community where I am an active member
- [x] Same order as the community feed, without pinning: Urgent → Important → the rest, newest first in each (user's decision 2026-12-01)
- [x] Each post shows its community's name and opens the post when clicked
- [x] The "Important" filter and the badge of unread Important/Urgent posts on the home feed (FR-27)

## Implementation notes

### Decisions (the user, 2026-12-01)

- Pinning gives no priority on the home feed: Urgent → Important → the rest, newest first in each. Pinned posts still show their pin icon.
- Posts of archived communities are left out of the home feed; they stay readable inside the community.

### Plan

- **Which posts:** published, unexpired posts of non-archived communities where the user has an active membership (a guest whose access expired is out). Hidden posts (CT-100) show only to their author here; moderators see and handle them in the community feed. Membership, not directory visibility: a public community the user has not joined is not in their home feed.
- **Application:** `IPostRepository.ListHomeAsync` and `PostService.ListHomeAsync(user, page, pageSize, importantOnly)`; `IPostReadRepository.CountUnreadImportantHomeAsync` and `ReadService.CountUnreadImportantHomeAsync` (same rules as the community badge, across those communities). `PostRow` gains the community name.
- **Api:** `HomeEndpoints`: `GET /api/me/feed?page=&pageSize=&important=` and `GET /api/me/feed/important/unread`, signed-in users only. Items are `PostResponse` with a new optional `CommunityName`; the per-community flags (edit, read statistics, react, unhide) are worked out once per community on the page.
- **Web:** `Home.razor` shows the feed with the All / Important filter and the unread badge, reusing `PostFeed` (a home mode without a community: loads `/api/me/feed`, confirms and reloads through each post's own community). `PostCard` shows the community name as a link to the community when the post carries it; the title opens the post as today. No pinning from the home feed.
- **Realtime:** the home feed reloads when the page opens or the filter changes; live updates stay in the community feed (each community is its own hub group). Noted as a possible follow-up.
- **Tests:**
  - criterion 1: integration `HomeFeedTests`: posts from two communities the user belongs to; not from a community they left or never joined, an archived one, an expired guest membership, drafts, expired or hidden posts (but their own hidden post);
  - criterion 2: integration: order Urgent → Important → newest across communities, pinned post not first;
  - criterion 3: integration: `CommunityName` filled; bUnit: the card shows the community link and the title opens the post;
  - criterion 4: integration: `important=true` and the unread count across communities (drops after opening a post); bUnit: Home filter and badge.
- **Risks:** the query spans communities, so it filters by the user's memberships in SQL (index on memberships by user); paging stays offset-based like the community feed.

### Done (2026-12-01)

- As planned. The rights per post (edit, read statistics, unhide, react) come from one read for all the communities on the page (`CommunityAuthorizer.AllowedAsync`, `ICommunityAccessReader.GetManyAsync`) with the same rules as single checks. The feed and the badge share one query of the user's home posts (`HomeFeedQuery`), so they cannot drift apart. Home loads after its first render (not while prerendering) and recounts the badge after a read confirmation.
- Not done: live updates on the home feed (it reloads when opened or filtered); posts are sorted in the database per request, fine at our scale, to revisit with keyset paging if home pages get slow.
- Changed files: `Application/Posts/IPostRepository.cs`, `IPostReadRepository.cs`, `PostService.cs`, `ReadService.cs`; `Application/Authorization/CommunityAuthorizer.cs`, `ICommunityAccessReader.cs`; `Infrastructure/Persistence/Repositories/PostRepository.cs`, `PostReadRepository.cs`, `HomeFeedQuery.cs`, `CommunityAccessReader.cs`; `Api/Endpoints/HomeEndpoints.cs`, `Program.cs`; `Contracts/Posts/PostContracts.cs` (`PostResponse.CommunityName`); `Web/Api/ConeApiClient.cs`, `Web/Components/Pages/Home.razor`, `Posts/PostFeed.razor`, `Posts/PostCard.razor`.
- Tests: integration `HomeFeedTests` (which communities and posts, order without pinning, Important filter and badge matching the feed, paging, anonymous 401); `CommunityAuthorizerTests.AllowedAsync_...`; bUnit `HomeFeedTests` (community name and links, filter and badge, empty state, no pinning without a community, confirming in the post's own community and recounting the badge).
- By hand: sign in as a member of two communities, check the home page lists both with their names, Urgent first, the Important filter and the badge.

## Open questions

_None._ The pinned-posts question was answered (see Decisions).
