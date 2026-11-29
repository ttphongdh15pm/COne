---
id: CT-021
title: "Channels in a community"
epic: EP-02
type: Story
priority: P0
points: 3
status: done
depends_on: [CT-020]
urs: [FR-11]
spec: [TS-6.3]
sprint: 2
---

# CT-021 · Channels in a community

## Acceptance criteria

- [x] Every community comes with a "General" channel
- [x] Owners/Moderators create, rename, reorder and archive channels
- [x] Per-channel posting rights (Moderators only, or every Member)

## Implementation notes

**Plan and decisions (2026-11-28)**

- The default channel is stored as `General` (created with the community in CT-020) and shown in the user's language ("Chung" / "General"). After renaming the default channel, the new name is shown.
- Domain `Channel`: `Rename`, `MoveTo`, `Archive` (not allowed for the default channel), `Restore`.
- Channel names are unique within a community, compared case-insensitively, archived channels included (the DB index covers every channel). Duplicates return `409`.
- Ordering: `PUT .../channels/order` takes the full list of ids in the new order; missing or repeated ids return `400`.
- Permissions: listing channels needs `ReadPosts` (members); changes need `ManageChannels` (Owner, Moderator). A channel of another community returns `404` (the filter checks `channelId`).
- Per-channel posting rights: the `MembersCanPost` flag (on: every Member; off: Moderators/Owners only). The CT-011 matrix already uses this flag; the posting endpoint comes in CT-030.
- Web: the channel list on the community page (for members), the `/communities/{id}/channels` page to manage them (add, rename, toggle posting rights, move up/down, archive/restore).

**Main files**: `src/COne.Domain/Communities/Channel.cs`; `src/COne.Application/Communities/ChannelService.cs`, `IChannelRepository.cs`;
`src/COne.Infrastructure/Persistence/Repositories/ChannelRepository.cs`; `src/COne.Api/Endpoints/ChannelEndpoints.cs`;
`src/COne.Contracts/Communities/ChannelContracts.cs`; `src/COne.Web/Components/Pages/Communities/ChannelManager.razor`, `CommunityDetail.razor`,
`src/COne.Web/Components/Communities/ChannelList.razor`, `ChannelLabels.cs`; translations.

**Checks**: CI green at run 46152449749 (commit `feat(CT-021)`): 5 integration tests `ChannelEndpointTests` with a real PostgreSQL, 9 bUnit tests `ChannelPagesTests`.

**Tests**: `ChannelTests`, `ChannelServiceTests`, `ChannelEndpointTests` (Integration), `ChannelPagesTests` (bUnit).

## Open questions

- Blocking posts in archived channels: done with the posting endpoint in CT-030.
