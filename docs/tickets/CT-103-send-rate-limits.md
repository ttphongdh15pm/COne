---
id: CT-103
title: "Sending rate limits (anti-spam)"
epic: EP-10
type: Tech
priority: P0
points: 3
status: todo
depends_on: [CT-080]
urs: [FR-84]
spec: [TS-16]
sprint: 7
---

# CT-103 · Sending rate limits (anti-spam)

## Acceptance criteria

- [ ] A limit on community-wide posts/events per hour, configurable per community
- [ ] A limit on "remind again" (once every 24h, as in CT-032, CT-063)
- [ ] API rate limits per user and IP, returning 429 with `Retry-After`

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
