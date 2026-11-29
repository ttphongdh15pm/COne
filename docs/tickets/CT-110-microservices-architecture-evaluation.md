---
id: CT-110
title: "Evaluate splitting the backend into microservices run with docker compose"
epic: EP-00
type: Tech
priority: P2
points: 13
status: todo
depends_on: [CT-001, CT-009, CT-101]
urs: []
spec: [TS-2, TS-3, TS-4]
sprint: null
---

# CT-110 · Evaluate splitting the backend into microservices run with docker compose

## Description

As the operations and development team, we want the backend split into small services, one container each in `docker compose` (and `podman compose`), so that parts can be deployed, scaled and restarted independently.

Today (TS-2): one `api` (a modular monolith: Domain/Application/Infrastructure split by layer, not yet by business area), one `worker` (Hangfire) and `web`, sharing one PostgreSQL. A 13-point ticket: **do part 1 first**; part 2 only starts after the ADR is approved and split into child tickets.

## Acceptance criteria

**Part 1: decision (ADR)**

- [ ] A new ADR comparing at least 3 options: keep the modular monolith, split into 2–3 large services, microservices per business area; each with its cost (extra RAM/CPU, number of containers), risks and measurable benefits
- [ ] The proposed services with clear business boundaries (for example communities/members, announcements/comments, documents, calendar, notifications, search) and the tables each service owns
- [ ] How services talk to each other (synchronous HTTP and/or a self-hosted message broker such as RabbitMQ/NATS), no cloud services (ADR-0001)
- [ ] How data is split: one PostgreSQL with several schemas, or one database per service; how consistency is kept (outbox) for actions that touch several services
- [ ] A step-by-step split plan, each step a child ticket of ≤ 8 points, with the app working after every step
- [ ] The user approves the ADR

**Part 2: implementation (after the ADR is approved; details in child tickets)**

- [ ] Each service has its own image and entry in `deploy/compose.yaml`, with a healthcheck; `docker compose ... config -q` and `podman compose up` work
- [ ] Caddy routes `/api/...` to the right service; the web and desktop clients need no address changes
- [ ] Community permissions (TS-6.3) and Keycloak token validation stay the same in every service
- [ ] Architecture tests stop a service from referencing another service's code or tables
- [ ] Every existing test stays green; new integration tests cover communication between services
- [ ] Measured again on the TS-17 server sizing: idle RAM grows no more than the ADR allows; API response times are no worse than the CT-101 targets

## Technical notes

- Keeping today's principles while splitting: stateless Api, idempotent jobs (TS-2), realtime over SignalR (TS-3); Worker → Api notifications through PostgreSQL `NOTIFY` (CT-031) may have to move to a broker.
- No requirement in `docs/URS.md` asks for microservices; NFR-10 only requires self-hosted containers. If this is a firm requirement, it needs adding to the URS.

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

1. What is the main goal of the split: scaling under load, deploying parts independently, several teams working in parallel, or an organizational requirement? The goal decides how many services to split into.
2. Should this requirement be added to the URS (for example as a new NFR)? Claude does not edit the URS.
3. When: before the MVP (slowing the remaining features) or after the MVP runs well and there are load figures from CT-101/CT-107?
4. How much RAM/CPU does the deployment server have? Each .NET service adds about 100–200 MB of RAM when idle.
