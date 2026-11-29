---
id: CT-011
title: "RBAC permission model per community/channel"
epic: EP-01
type: Tech
priority: P0
points: 8
status: done
depends_on: [CT-004, CT-010]
urs: [FR-03]
spec: [TS-6.2, TS-6.3]
sprint: 2
---

# CT-011 · RBAC permission model per community/channel

## Description

Permissions are checked on 2 levels: the system role (Admin) and the role in each community (Owner, Moderator, Member, Guest).

## Acceptance criteria

- [x] An approved permission matrix (action × role), kept in the documents and in configuration
- [x] A permission middleware/policy shared by every API
- [x] Owners can turn "Members may post" on/off per channel
- [x] Guests have an expiry date; they lose their rights automatically when it passes
- [x] Automated tests for every cell of the permission matrix

## Implementation notes

- 2026-11-28: The user approved the permission matrix in TS-6.3.
- Coding plan after approval (2 parts, one push each):
  1. Domain: `CommunityPermission` (enum of actions) + `PermissionMatrix` (lookup per role, expired Guests), a test for every cell of the matrix.
  2. Application: `IPermissionService.CanAsync(userId, communityId, permission)`; Api: a shared `RequirePermission(...)` helper for every endpoint, 403/404 per TS-6.3; the Admin role from Keycloak's `realm_access.roles` claim.
- The per-channel "Members may post" flag already exists as `channels.members_can_post` (CT-004).
- Both parts done, CI green at `6ba5367`: `PermissionMatrix`, `CommunityPermission`, `Channel.SetMembersCanPost`; `CommunityAuthorizer`, port `ICommunityAccessReader` + `CommunityAccessReader` (EF); `CurrentUserResolver` (role `cone-admin`), `CommunityPermissionFilter` + `RequireCommunityPermission`. The realm gained the `cone-admin` role.
- Tests: `PermissionMatrixTests` (every cell of the matrix), `CommunityAuthorizerTests`, `CommunityPermissionFilterTests`, `CommunityAccessReaderTests` (real PostgreSQL).
- Turning "Members may post" on/off: exists in the Domain (`Channel.SetMembersCanPost`) and in the permission table (`ManageChannels`); the endpoint and screen come in CT-021.
- Ticket closed: the user works directly on `main`, no PR needed.

## Open questions

_None._
