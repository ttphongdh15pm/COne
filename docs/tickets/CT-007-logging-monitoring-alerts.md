---
id: CT-007
title: "Logging, monitoring, alerts"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-003]
urs: [NFR-09]
spec: [TS-14]
sprint: 1
---

# CT-007 · Logging, monitoring, alerts

## Acceptance criteria

- [ ] Prometheus, Grafana, Loki run as containers in the same stack
- [ ] Structured (JSON) logs with a correlation ID across each request
- [ ] Metrics: API error rate, p95 latency, queue length, delivery failure rate, disk space
- [ ] Alerts by internal email at the thresholds in TS-14
- [ ] No sensitive data (tokens, passwords, file contents) in logs

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
