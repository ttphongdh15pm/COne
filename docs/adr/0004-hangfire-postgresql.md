# ADR-0004: Scheduled jobs and queues with Hangfire on PostgreSQL

- **Status:** Accepted (2026-11-29, CT-006)
- **Date:** 2026-11-28
- **Ticket:** CT-006

## Context

We need scheduled jobs (publishing posts, reminders) and bulk sending (NFR-03), with as few containers as possible.

## Options

| Option | Pros | Cons |
| --- | --- | --- |
| **Hangfire + PostgreSQL** | No extra container; dashboard; built-in retries | Lower throughput than a dedicated broker |
| Quartz.NET + RabbitMQ | Powerful, flexible | Extra container, more complex |

## Decision

Use Hangfire, store jobs in PostgreSQL, run the Hangfire server in `COne.Worker`. Revisit if load testing (CT-107) fails.

## Consequences

- The Hangfire dashboard is for admins only, behind the reverse proxy
- Jobs must be idempotent (TS-10)
