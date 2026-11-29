---
id: CT-009
title: "Compose files that run on Docker and Podman"
epic: EP-00
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-001]
urs: [NFR-10]
spec: [TS-3, TS-4, TS-5]
sprint: 1
---

# CT-009 · Compose files that run on Docker and Podman

## Description

Package the whole stack (proxy, api, worker, db, SeaweedFS, search, Keycloak, ClamAV, Gotenberg, monitoring) into compose files shared by Docker and Podman.

## Acceptance criteria

- [x] `compose.yaml`, `compose.dev.yaml`, `compose.prod.yaml`, `.env.example` following the structure in the spec
- [ ] One `up -d` builds the whole stack from an empty machine on Docker Desktop (Windows, macOS) and Podman Desktop / rootless Podman (Linux)
- [ ] Every service has a healthcheck; dependent services wait for the others to be healthy
- [x] Only the reverse proxy opens public ports; the backend network is `internal`
- [x] Images pinned to fixed versions, never `latest`; self-built images run as a non-root user
- [ ] Docker/Podman differences handled: ports < 1024, SELinux `:Z` labels, full image names, start on boot (Quadlet / systemd)
- [ ] TLS with internal CA certificates or Caddy's `tls internal`
- [ ] A README with installation steps for both Docker and Podman

## Implementation notes

The skeleton is in `deploy/` (2026-11-28) and passes `docker compose config -q` for dev and prod. Remaining: healthchecks for `api`, `worker`, `auth`; a trial on rootless Podman; the Keycloak realm configuration; the README.

- 2026-11-28: `docker compose config -q` passes for dev and prod; secret scripts `scripts/init-secrets.sh` / `.ps1`.
- Remaining: no real `up` yet; healthchecks for `api`, `worker`, `auth`; a trial on rootless Podman; the Keycloak realm; the installation README.
- 2026-11-28: CI builds the `api` and `worker` images (non-root user) and passes Trivy.

## Open questions

_None._
