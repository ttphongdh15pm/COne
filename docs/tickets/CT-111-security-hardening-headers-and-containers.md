---
id: CT-111
title: "Harden the proxy and the containers"
epic: EP-11
type: NFR
priority: P0
points: 3
status: todo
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

- [ ] HTTPS only with TLS 1.2 or 1.3; a TLS 1.1 connection is refused
- [ ] Every response from the proxy carries HSTS, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, a `Permissions-Policy`, and a Content-Security-Policy that forbids framing (`frame-ancestors 'none'`), plug-ins and foreign scripts; Keycloak keeps its own CSP; the `Server` header is removed
- [ ] Every container: all Linux capabilities dropped (only the ones a service really needs added back, each with a comment), `no-new-privileges`, and a non-root user where the image allows it; read-only root file system for the proxy and COne's own services
- [ ] CI starts the whole stack with these settings, checks that every service becomes healthy or running, checks the headers and TLS versions, and fails if a service in the compose files lacks the settings

## Technical notes

TS-16 lists the targets. The app images already run as `$APP_UID`, and Trivy already blocks Critical image findings in CI (CT-112 extends it).

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
