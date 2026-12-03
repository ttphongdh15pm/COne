---
id: CT-113
title: "Review against the OWASP Top 10 and test authorization everywhere"
epic: EP-11
type: NFR
priority: P0
points: 3
status: todo
depends_on: []
depends_note: "Split from CT-106 (approved by the user on 2026-12-03)"
urs: [NFR-01]
spec: [TS-16, TS-6]
sprint: 8
---

# CT-113 · Review against the OWASP Top 10 and test authorization everywhere

## Description

As the team, we want the application checked against the OWASP Top 10, with automated tests for the access rules, so that a missing permission check or an injectable input is found by a test and not by an attacker.

## Acceptance criteria

- [ ] A test lists every Api endpoint and fails when one has no authorization (only health and meta may be anonymous)
- [ ] Cross-community tests (IDOR): for each kind of object (post, comment, file, report, member, channel), a user of another community gets 404 or 403 when using its id
- [ ] CSRF, XSS (stored content, file downloads served from the same origin) and injection checked, each with a test or a written reason
- [ ] A findings report in `docs/security/` covering each OWASP Top 10 category: what was checked, what was found, what was fixed or ticketed

## Technical notes

TS-16, TS-6.3 (permission matrix).

Found by CT-111, to cover under A02/A07: ASP.NET data protection keys are not persisted (the containers' home folder is in memory), so web sign-in cookies and antiforgery tokens do not survive a restart and would not work across two web replicas. Also from CT-111's review: Keycloak's admin console and `master` realm are reachable through `/auth/*`.

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
