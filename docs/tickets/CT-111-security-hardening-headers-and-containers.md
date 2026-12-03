---
id: CT-111
title: "Harden the proxy and the containers"
epic: EP-11
type: NFR
priority: P0
points: 3
status: review
depends_on: []
depends_note: "Split from CT-106 (approved by the user on 2026-12-03)"
urs: [NFR-01, NFR-10]
spec: [TS-16, TS-5, TS-4]
sprint: 8
---

# CT-111 · Harden the proxy and the containers

## Description

As an operator, I want every response to carry the standard security headers and every container to run with the least privileges it needs, so that a bug in one part cannot easily be turned into a bigger attack.

## Acceptance criteria

- [x] HTTPS only with TLS 1.2 or 1.3; a TLS 1.1 connection is refused
- [x] Every response from the proxy carries HSTS, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, a `Permissions-Policy`, and a Content-Security-Policy that forbids framing (`frame-ancestors 'none'`), plug-ins and foreign scripts; Keycloak keeps its own CSP; the `Server` header is removed
- [x] Every container: all Linux capabilities dropped (only the ones a service really needs added back, each with a comment), `no-new-privileges`, and a non-root user where the image allows it; read-only root file system for the proxy and COne's own services
- [x] CI starts the whole stack with these settings, checks that every service becomes healthy or running, checks the headers and TLS versions, and fails if a service in the compose files lacks the settings

## Technical notes

TS-16 lists the targets. The app images already run as `$APP_UID`, and Trivy already blocks Critical image findings in CI (CT-112 extends it).

## Implementation notes

### Plan (2026-12-03)

- **Caddyfile:** TLS `protocols tls1.2 tls1.3`; a `security_headers` snippet (HSTS one year, nosniff, Referrer-Policy, Permissions-Policy, X-Frame-Options as fallback, `Server` and `X-Powered-By` removed, applied after the upstream answered). Content-Security-Policy per route:
  - web app: scripts only from COne (`script-src 'self'`), inline style attributes allowed (Radzen needs them), WebSocket to the same host, no framing, no plug-ins;
  - Api: `default-src 'none'` (JSON only);
  - stored files (`/cone-uploads`, `/cone-previews`): no scripts at all, so an uploaded HTML or SVG file opened in the browser cannot run as COne;
  - Keycloak: its own policy wins, ours is a fallback; Hangfire dashboard: inline scripts allowed (it needs them, admins only).
- **Web:** `<ImportMap />` removed: it is an inline script, which the policy forbids; modules load by their plain path.
- **compose.yaml:** an `x-hardened` anchor (`cap_drop: [ALL]`, `no-new-privileges`) on every service; `x-hardened-app` adds a read-only root file system with `/tmp` and the home folder in memory for web, api and worker; the proxy is read-only too and keeps only `NET_BIND_SERVICE`; Valkey runs as its own user; Postgres and ClamAV get back the capabilities their entrypoints need to set up folders before dropping to their own users (CHOWN, DAC_OVERRIDE, FOWNER, SETGID, SETUID). Keycloak, Meilisearch, SeaweedFS and Gotenberg need none.
- **CI (`scripts/check-hardening.sh`):** fails when a service in the dev or prod combination lacks the settings; then the compose job starts the whole stack from the images it just built (`up --wait`), and checks non-root users, the headers on each route, and TLS 1.2/1.3 accepted, 1.1 refused.
- **Risk:** a third-party image may need a capability I did not foresee; the CI start shows it with the logs.
### Done (2026-12-03)

- As planned. CI's compose job now starts the full stack (13 containers) from the freshly built images with the hardened settings, waits until every service is healthy or running, and checks users, headers on six kinds of routes (web, Api, stored files, Keycloak, Caddy's own errors) and TLS versions (`scripts/check-hardening.sh --running`).
- Starting the stack in CI for the first time found two old faults, fixed here: the SeaweedFS and Meilisearch healthchecks never passed (busybox `wget --spider` sends HEAD; SeaweedFS listened on the container IP only, now `-ip.bind=0.0.0.0`).
- Test infrastructure: the Api test hosts share one logger factory, because Hangfire keeps its log provider in a static and failed with `ObjectDisposedException` once the host that set it was disposed (it broke 9 integration tests in one run).
- Seen once, not fixed here: `NotificationPipelineTests.Overlapping_fan_outs_never_notify_a_member_twice` hit a PostgreSQL deadlock (40P01) on CI; two overlapping fan-outs can deadlock in production too. Worth a ticket with the other flaky tests noted in CT-109.
- Changed files: `deploy/Caddyfile`, `deploy/compose.yaml`, `deploy/compose.dev.yaml`, `scripts/check-hardening.sh`, `.github/workflows/ci.yml`, `src/COne.Web/Components/App.razor`, `tests/COne.Api.IntegrationTests/ApiFactory.cs`, `docs/TECH_SPEC.md` (TS-16).
- By hand on a real install: open the web app, sign in, post with a picture and an attachment, open the Hangfire dashboard, and watch the browser console for Content-Security-Policy errors; check `docker compose up` with Podman too.
- **Found on the way, for CT-113:** ASP.NET data protection keys are not persisted (web sign-in cookies do not survive a restart and would not work with two web replicas).

## Open questions

_None._
