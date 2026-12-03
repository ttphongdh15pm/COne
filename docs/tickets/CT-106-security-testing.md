---
id: CT-106
title: "Security testing"
epic: EP-11
type: NFR
priority: P0
points: 3
status: todo
depends_on: []
depends_note: "The MVP stories; DAST needs Staging (CT-003). Split on 2026-12-03: hardening CT-111, CI scans CT-112, OWASP review CT-113"
urs: [NFR-01]
spec: [TS-16]
sprint: 8
---

# CT-106 · Security testing

## Acceptance criteria

- [ ] DAST on Staging (for example OWASP ZAP), no High findings left
- [ ] Penetration test before go-live, no High/Critical findings left
- [ ] CT-111, CT-112 and CT-113 are done

Split on 2026-12-03 (approved by the user): the OWASP Top 10 review goes to CT-113, SAST and image scanning to CT-112, non-root containers, dropped capabilities, TLS and security headers to CT-111. What stays here needs Staging (CT-003) or people outside the team.

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
