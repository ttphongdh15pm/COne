---
id: CT-090
title: "Search index infrastructure"
epic: EP-09
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-004]
urs: [FR-70]
spec: [TS-13]
sprint: 7
---

# CT-090 · Search index infrastructure

## Acceptance criteria

- [ ] Meilisearch runs in a container
- [ ] Indexes posts, events, document names/metadata
- [ ] The index is updated within ≤ 30 seconds of creating/editing/deleting
- [ ] Vietnamese with and without diacritics ("thong bao" finds "thông báo")
- [ ] Results filtered by the searcher's permissions in the query itself

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
