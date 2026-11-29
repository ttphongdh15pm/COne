---
id: CT-003
title: "Dev / Staging / Production environments and CD"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-002]
urs: [NFR-09]
spec: [TS-4]
sprint: 1
---

# CT-003 · Dev / Staging / Production environments and CD

## Acceptance criteria

- [ ] Dev runs on Docker Desktop or Podman Desktop; Staging and Production run on internal Linux servers (Docker Engine or Podman)
- [ ] Environments configured with layered compose files (`compose.yaml` + `compose.<env>.yaml`), kept in Git
- [ ] Automatic deployment to Staging on merge to `main`; Production needs manual approval
- [ ] Rollback by changing the image tag
- [ ] Secrets through Docker/Podman secrets, never in the repository

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
