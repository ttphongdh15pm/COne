---
id: CT-017
title: "Web sign-in through Keycloak and Api calls"
epic: EP-01
type: Story
priority: P0
points: 8
status: in-progress
depends_on: [CT-010, CT-016]
urs: [FR-01, NFR-01]
spec: [TS-6.1, TS-23]
sprint: 2
---

# CT-017 · Web sign-in through Keycloak and Api calls

## Description

As a user, I want to sign in to the website with my company account, and the website calls the Api on my behalf.

## Acceptance criteria

- [x] `COne.Web` signs in with OpenID Connect (Authorization Code + PKCE) against Keycloak; `HttpOnly`, `Secure`, `SameSite=Lax` session cookie
- [x] Tokens stay on the server (BFF model) and never reach the browser
- [x] The typed `HttpClient` calling the Api attaches the access token and refreshes it when it expires
- [ ] Not signed in redirects to the sign-in page; signing out ends the session on both the web and Keycloak
- [ ] After sign-in the language comes from `users.locale` if the user has not chosen one by cookie
- [x] Tests: a page that requires sign-in redirects to Keycloak; the Api client sends the `Authorization` header

## Implementation notes

- 2026-11-28: Code done, CI green at `fdf6536` (red at first because sign-out did not reject requests without an antiforgery token; fixed):
  - `src/COne.Web/Authentication/`: `WebAuthentication` (cookie + OIDC, sign-in/sign-out), `TokenStore`, `AccessTokenProvider`, `KeycloakTokenRefresher`, `SignInCompletion`
  - `src/COne.Web/Api/ConeApiClient.cs`; page `/account/denied`; user menu in the header; every page has `[Authorize]`
  - Tests: redirect flow to Keycloak (PKCE), public pages, antiforgery on sign-out, domain check at sign-in, token refresh, token attached to Api calls
  - Compose: environment variables for the web, forwarded headers
- Remaining (MANUAL, needs `compose up`): real sign-in and sign-out with Keycloak; check that the language comes from `users.locale` on the first sign-in.

## Open questions

_None._
