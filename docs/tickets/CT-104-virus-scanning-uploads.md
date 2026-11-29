---
id: CT-104
title: "Virus scanning for uploaded files"
epic: EP-11
type: NFR
priority: P0
points: 5
status: todo
depends_on: [CT-005, CT-006]
urs: [NFR-01]
spec: [TS-9, TS-16]
sprint: 4
---

# CT-104 · Virus scanning for uploaded files

## Acceptance criteria

- [ ] Every uploaded file is scanned asynchronously by a ClamAV container whose virus signatures update themselves
- [ ] Infected files are quarantined; the uploader and admins are notified
- [ ] Files cannot be downloaded until their scan is finished

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
