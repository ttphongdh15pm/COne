---
id: CT-006
title: "Queue and job scheduler"
epic: EP-00
type: Tech
priority: P0
points: 5
status: done
depends_on: [CT-003]
urs: [NFR-03, FR-21, FR-43]
spec: [TS-10]
sprint: 1
---

# CT-006 · Queue and job scheduler

## Description

Infrastructure for scheduled jobs (publishing posts, reminders) and bulk sending.

## Acceptance criteria

- [x] Hangfire with the PostgreSQL store (no RabbitMQ needed for the MVP)
- [x] Scheduled jobs run on time, within 1 minute
- [x] Retries with backoff (for example 3 attempts: 1, 5, 15 minutes), then Failed and an alert
- [x] Idempotent jobs: running again sends nothing twice to the same person
- [x] Hangfire dashboard showing waiting, failed and finished jobs, admins only
- [x] Several worker instances never process the same job twice

## Implementation notes

**Design (2026-11-29)**: see TS-10, "Implementation (CT-006)".

- Packages: `Hangfire.Core`, `Hangfire.NetCore`, `Hangfire.AspNetCore` 1.8.23, `Hangfire.PostgreSql` 1.20.12; `Newtonsoft.Json` pinned to 13.0.4 because Hangfire.Core allows an older version with a published vulnerability.
- Worker: the Hangfire server (`HeartbeatService` removed), registering the recurring job `cleanup-idempotency-keys` (daily at 02:00 UTC).
- Api: `AddConeJobs(prepareSchema: false)` and the `/ops/jobs` dashboard (OIDC + a separate cookie, admin-only policy).
- New table `job_idempotency_keys` (migration `AddJobIdempotencyKeys`).
- Infrastructure: Caddy forwards `/ops/*` to the Api; Keycloak's `cone-web` gets the redirect `/ops/signin-oidc`; the Api receives `Operations__ClientSecret`.

**Main files**: `src/COne.Application/Jobs/*`, `src/COne.Infrastructure/Jobs/*`, `src/COne.Api/Jobs/JobsDashboard.cs`, `src/COne.Worker/*`,
`deploy/compose.yaml`, `deploy/Caddyfile`, `deploy/keycloak/import/cone-realm.json`, TS-10, ADR-0004 (Accepted), `docs/runbook.md`.

**Checks**: CI green at run 46208749841. Remaining manual check with `compose up`: open `/ops/jobs` with a `cone-admin` account (and see an ordinary account blocked).

**Tests**: `BackgroundJobTests` (Integration, real PostgreSQL: two servers run 40 jobs, each exactly once; scheduled jobs run on time; retry policy; a job that fails for good logs an alert; `RunOnceAsync` does not repeat work and releases the key on failure; old keys cleaned up), `JobsDashboardTests` (not signed in redirects to Keycloak, a bearer token does not open it, admins only through the policy, roles read from the access token).

## Open questions

- The alert channel for Failed jobs is currently an Error-level log (EventId 6001); email/notifications to admins come with monitoring (TS-14) or notifications (CT-08x).
