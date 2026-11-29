---
id: CT-022
title: "Member management"
epic: EP-02
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-020]
urs: [FR-12]
spec: [TS-6.3]
sprint: 2
---

# CT-022 · Member management

## Acceptance criteria

- [x] Invite people who already have an account (search by name/email, one or several people, paste a list of emails), choosing the role when inviting; invitees are notified and accept/decline in the app, no email is sent (the user's decision, 2026-11-29)
- [x] Approve/reject join requests; the requester is notified of the result
- [x] Change member roles, remove members
- [x] Members leave a community themselves (except the last Owner)
- [x] The member list has search and paging

## Implementation notes

**The user's decision (2026-11-29)**: only invite people who are already in the system; invitees are notified in the app and accept themselves; no email. The inviter chooses the role when inviting, and member managers may change roles or remove members.

**Design**

- Domain: `Invitation` (Pending → Accepted/Declined/Cancelled), `JoinRequest` (Pending → Approved/Rejected), `Membership.ChangeRole`, `PermissionMatrix.CanAssignRole`.
  New tables `invitations`, `join_requests` (migration `AddInvitationsAndJoinRequests`); each person has at most one pending invitation/request per community (partial unique index).
- Role when inviting: Owners choose any role, Moderators only Member or Guest; Guests need an expiry date (the end of that day in the user's time zone).
- Changing roles: Owners only (`ChangeRoles` per the approved TS-6.3 matrix). Removing members: Owners remove anyone, Moderators remove Members/Guests (`ManageMembers` + `CanRemoveMember`).
- The last Owner cannot be demoted, removed or leave (`409`).
- In-app notifications: written to the `notifications` table (types `community.invitation`, `community.invitation.accepted/declined`, `community.join.requested/approved/rejected`, `community.member.removed`). The notification bell comes in CT-081; until then invitations show on the Communities page ("Invitations for you") and request status on the community card ("Awaiting approval").
- Member list: search by name/email (ILIKE), 20 per page (at most 100), visible to every member (`ReadPosts`).
- System admins count as Owners.

**Api**: `GET .../members`, `PUT .../members/{userId}/role`, `DELETE .../members/{userId}`, `POST .../leave`, `GET|POST .../invitations`, `DELETE .../invitations/{id}`,
`GET|POST .../join-requests`, `POST .../join-requests/{id}/approve|reject`, `GET /api/me/invitations`, `POST /api/me/invitations/{id}/accept|decline`, `GET /api/users?search=`.

**Web**: page `/communities/{id}/members` (list, search, paging, invite, approve requests, pending invitations, change roles, remove with confirmation); a "Leave community" button with confirmation; invitations and the "Ask to join" button on the Communities page.

**Checks**: CI green at run 46203732761: 10 integration tests `MemberEndpointTests` with a real PostgreSQL, 14 bUnit tests `MemberPagesTests`.

**Tests**: `InvitationTests`, `JoinRequestTests`, `MembershipRoleTests`, `MemberEndpointTests` (Integration), `MemberPagesTests` (bUnit), `MigrationTests` (added a check that the model matches the migrations).

## Open questions

_None._ (Settled on 2026-11-29: only Owners change roles; Moderators invite Members/Guests and remove Members/Guests, matching the TS-6.3 matrix.)
