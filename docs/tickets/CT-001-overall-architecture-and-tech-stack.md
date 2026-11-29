---
id: CT-001
title: "Design the overall architecture and settle the tech stack"
epic: EP-00
type: Tech
priority: P0
points: 5
status: in-progress
depends_on: [CT-101]
urs: [NFR-01..09]
spec: [TS-2, TS-3, TS-20]
sprint: null
---

# CT-001 · Design the overall architecture and settle the tech stack

## Description

Write the architecture document: services, data flows, choice of database, storage, queue, search, realtime notifications, deployment environments.

## Acceptance criteria

- [ ] An architecture diagram (C4 Context + Container levels)
- [ ] ADRs (Architecture Decision Records) for: database, jobs/queue, search, S3 file store, Docker or Podman, desktop editor library
- [x] Every server component runs as a container, with no dependency on cloud services
- [ ] Server sizing estimate (CPU, RAM, disk) for the expected number of users
- [ ] Approved by the Tech Lead and the PO

## Implementation notes

- 2026-11-28: A Mermaid architecture diagram in TS-2 (not yet in C4 form) and ADR-0001 (self-hosting), ADR-0002 (.NET 10 + Avalonia), ADR-0003 (SeaweedFS), ADR-0004 (Hangfire). Missing: ADRs for search and the desktop editor, server sizing from real user numbers (waiting for CT-101), approval by the Tech Lead and PO.

## Open questions

_None._
