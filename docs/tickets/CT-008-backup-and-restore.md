---
id: CT-008
title: "Backup and restore"
epic: EP-00
type: Tech
priority: P0
points: 4
status: todo
depends_on: [CT-003]
urs: [NFR-09]
spec: [TS-15]
sprint: 1
---

# CT-008 · Backup and restore

## Acceptance criteria

- [ ] A `backup` container runs `pg_dump` daily, keeping at least 30 days
- [ ] SeaweedFS data is copied daily to a second drive/server
- [ ] Backups are stored off the application server
- [ ] A restore runbook exists; a restore drill succeeds on Staging
- [ ] Target RPO / RTO written down (proposed RPO 24h, RTO 4h, awaiting approval)

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
