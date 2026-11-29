---
id: CT-015
title: "Desktop app installer and self-update"
epic: EP-01
type: Tech
priority: P1
points: 5
status: todo
depends_on: [CT-014, CT-009]
urs: [NFR-05, NFR-10]
spec: [TS-21, TS-5]
sprint: 9
---

# CT-015 · Desktop app installer and self-update

## Acceptance criteria

- [ ] Velopack builds a Windows installer that installs without admin rights
- [ ] The update feed is static files served through Caddy at `/updates`
- [ ] The app checks for a new version on startup, downloads it in the background and updates when the user restarts
- [ ] CI builds the installer when a `desktop-v*` tag is created
- [ ] The installer is signed if a certificate is available (open question in TS-20)

## Implementation notes

- 2026-11-28: Moved to priority 2 (sprint 9): web first, desktop later (ADR-0005, NFR-05).

## Open questions

_None._
