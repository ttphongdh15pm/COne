---
id: CT-020
title: "Create and configure a community"
epic: EP-02
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-011]
urs: [FR-10]
spec: [TS-6.3]
sprint: 2
---

# CT-020 · Create and configure a community

## Description

As an Owner, I want to create a community with the right visibility so that it gathers the right people.

## Acceptance criteria

- [x] Enter the name, description, cover image and mode: Public / Private / Invite-only (cover image: PNG/JPEG/WebP/GIF, at most 5 MB, uploaded straight to the store through CT-005)
- [x] Public: everyone sees it and can join; Private: the name is visible, people must ask to join; Invite-only: not shown in the directory
- [x] The creator becomes the Owner automatically
- [x] The Owner edits the details and archives the community
- [x] Anyone may create communities; ordinary users have at most 5 active communities (setting `Communities:MaxPerUser`), system admins have no limit (the user's decision, 2026-11-28)

## Implementation notes

**Plan and decisions (2026-11-28)**

- Domain: `Slug` (diacritics removed, `đ` → `d`, lower case, joined with `-`, duplicates get `-2`, `-3`...), `Community.Update/Archive/Restore`.
- Application: `CommunityService` (create, edit, archive/restore, join, directory) and port `ICommunityRepository`.
  Creating a community makes the creator the Owner and adds a default "General" channel.
- Limit: only **unarchived** communities created by that person count; over the limit returns `409 Conflict`.
- Directory: Public and Private are shown to everyone; Invite-only only to members; archived communities only to members. Admins see everything.
- Archived communities cannot be joined.
- Api: `GET/POST /api/communities` (filter `RequireCurrentUser`), `GET/PUT /api/communities/{id}`, `POST .../archive`, `.../restore`, `.../join`, each route with `.RequireCommunityPermission(...)`.
- Web: `/communities` (mine + discover), `/communities/new`, `/communities/{id}`, `/communities/{id}/settings`.
- **Cover image** postponed, built together with file storage CT-005.

**Main files**: `src/COne.Domain/Communities/Slug.cs`, `Community.cs`; `src/COne.Application/Communities/*`;
`src/COne.Infrastructure/Persistence/Repositories/CommunityRepository.cs`; `src/COne.Api/Endpoints/CommunityEndpoints.cs`,
`Authorization/CurrentUserFilter.cs`; `src/COne.Contracts/Communities/CommunityContracts.cs`; `src/COne.Web/Components/Pages/Communities/*`,
`Components/Communities/*`, `Api/ConeApiClient.cs`, `Api/ApiResult.cs`; translations.

**Checks**: CI green at run 46149991100 (commit after e38cfd4): 9 integration tests `CommunityEndpointTests` with a real PostgreSQL, 11 bUnit tests `CommunityPagesTests`.

**Tests**: `SlugTests`, `CommunityTests`, `CommunityServiceTests`, `CommunityEndpointTests` (Integration), `CommunityPagesTests` (bUnit).

## Open questions

_None._ (Cover image done on 2026-11-29 together with CT-005: `CommunityCoverTests`, `CoverImageUploadTests`; a new image replaces the old one and deletes the old file.)
