---
id: CT-010
title: "SSO sign-in through Keycloak"
epic: EP-01
type: Story
priority: P0
points: 8
status: in-progress
depends_on: [CT-004, CT-009]
urs: [FR-01]
spec: [TS-6.1]
sprint: 2
---

# CT-010 · SSO sign-in through Keycloak

## Description

As a user, I want to sign in with my company account so that I do not need another password.

## Acceptance criteria

- [ ] Keycloak runs in a container; realm and clients configured with an import file in Git
- [ ] Separate accounts in Keycloak (no AD/LDAP); administrators create accounts; password policy and brute-force protection
- [x] The Api accepts OpenID Connect tokens from Keycloak; every endpoint requires sign-in by default (web sign-in: CT-017)
- [x] The first sign-in creates the user from the claims (name, email)
- [x] Only email domains on the allowed list are accepted (default `tma.com.vn`, configurable)
- [ ] Short-lived access tokens (≤ 1h) + refresh tokens; signing out revokes the refresh token

## Implementation notes

- 2026-11-28: Split as proposed: CT-010 covers only the server side; web sign-in is CT-017; desktop sign-in (PKCE, encrypted token storage) moved to CT-014.
- The user settled the domain: `@tma.com.vn`, and it must be configurable.
- Code done, CI green at `f7c1da5`:
  - `deploy/keycloak/import/cone-realm.json`, compose uses `--import-realm`
  - `src/COne.Api/Authentication/AuthenticationSetup.cs`: JWT validation, fallback policy
  - `src/COne.Application/Users/`: `EmailDomainPolicy`, `UserProvisioning`, port `IUserRepository`
  - `GET /api/me` in `src/COne.Api/Endpoints/MeEndpoints.cs`
  - Tests: `COne.Application.Tests`, `MeEndpointTests` (Testcontainers, tokens signed with a test key)
- Remaining (MANUAL, needs `compose up`): Keycloak imports the realm and issues real tokens; token lifetimes and refresh token revocation on sign-out (configured in the realm, not tried yet).
- 2026-11-28: The user chose separate Keycloak accounts, no AD. Added a password policy to the realm.

## Open questions

_None._ (2026-11-28: the user decided that administrators create accounts, no self-registration.)
