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
- **Found on the way, for CT-113:** ASP.NET data protection keys are not persisted (web sign-in cookies do not survive a restart and would not work with two web replicas). Written into CT-113's technical notes.

### Review fixes (2026-12-03)

The code review found two Major problems and several smaller ones; all fixed:

- **SeaweedFS was reachable from `edge`.** Its master (9333), volume (8080) and filer (8888) ports and their gRPC ports check no credentials; only S3 (8333) does. `-ip.bind=0.0.0.0` made them reachable from web, auth and antivirus, which share `edge` (before this ticket the server bound one container IP, which could also be the `edge` one). Now the store is on `backend` and a new internal network `storage`, shared only with the proxy. Reachable from `edge`: nothing of SeaweedFS. Reachable from `storage` (proxy only): all its ports; Caddy forwards only `/cone-uploads/*` and `/cone-previews/*` to 8333. The development overlay still puts it on `edge` to publish 8333. CI fails if the production combination puts it on `edge`.
- **Postgres ran as root** with five capabilities. It now runs as the image's `postgres` user (`999:999`) without capabilities. Services that stay root inside the container, without capabilities, each with the reason in compose.yaml and TS-16: proxy (ports 80/443 and the root-owned `caddy_data` volume with the local CA; keeps `NET_BIND_SERVICE`), SeaweedFS and Meilisearch (root-owned existing volumes), ClamAV (its entrypoint drops to `clamav` itself).
- The check script now: fails when Keycloak never answers; checks the status code and a policy fragment unique to each route, so Caddy's error fallback cannot pass for a route's own answer; checks Caddy's own error answer on `/updates/does-not-exist` (body `404 Not Found`); tests TLS 1.1 with a client that allows it, requiring the server's protocol version alert; rejects `privileged`, unconfined seccomp/AppArmor, `host` namespaces, a mounted engine socket and capabilities outside a per-service allow-list; rejects `root:*` users; checks Postgres's user.
- HSTS max-age comes from `HSTS_MAX_AGE` (one year by default, `0` in the development overlay, so a trusted local CA does not force https on every localhost port).
- Stored files: `frame-ancestors 'none'`, `form-action 'none'`, `base-uri 'none'`. Web app: `form-action 'self'` plus `CONE_SITE_URL`, since Chromium applies it to the redirect after sign-out's form post. `Cross-Origin-Opener-Policy: same-origin` on every answer.
- `COne.Web.Tests` checks that pages contain no inline script or inline event handler, so a re-added `<ImportMap />` fails the build.
- The shared test logger factory writes warnings and errors to the console instead of dropping everything.
- More changed files: `deploy/compose.dev.yaml`, `tests/COne.Web.Tests/Security/ContentSecurityPolicyTests.cs`, `docs/tickets/CT-113-...md`.

## Open questions

- Proposed new ticket (not filed yet): reliability of notification fan-out and flaky tests. `Overlapping_fan_outs_never_notify_a_member_twice` hit a PostgreSQL deadlock (40P01) once; two overlapping fan-outs can deadlock in production too. Also the occasional failures seen in CT-109 (`PostPagesTests` JS attach, `FileScanTests` upload 500).
- Left for later tickets (from the review): rate limits at the proxy (TS-16), restricting Keycloak's admin console and `master` realm (`/auth/admin/*`) to an admin network, `Cross-Origin-Resource-Policy`, and a Podman rootless run in CI.
