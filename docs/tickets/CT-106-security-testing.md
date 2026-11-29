---
id: CT-106
title: "Security testing"
epic: EP-11
type: NFR
priority: P0
points: 8
status: todo
depends_on: []
depends_note: "The MVP stories"
urs: [NFR-01]
spec: [TS-16]
sprint: 8
---

# CT-106 · Security testing

## Acceptance criteria

- [ ] Checked against the OWASP Top 10 (XSS, IDOR, injection, CSRF...)
- [ ] SAST in CI, DAST on Staging
- [ ] Container image vulnerability scanning (Trivy), no Critical findings left
- [ ] Containers run as a non-root user, unneeded capabilities dropped
- [ ] Penetration test before go-live, no High/Critical findings left
- [ ] TLS 1.2+ on every endpoint, security headers (CSP, HSTS)

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
