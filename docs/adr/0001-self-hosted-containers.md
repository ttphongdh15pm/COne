# ADR-0001: Self-host everything in containers, no cloud services

- **Status:** Accepted
- **Date:** 2026-11-28
- **Ticket:** CT-001

## Context

The project owner requires deployment on Docker Desktop or Podman, without cloud services (NFR-10).

## Decision

- Every server component runs in a container, declared in `deploy/compose*.yaml`
- The same files run with `docker compose` and `podman compose`
- Only open-source software or standard protocols (S3, OIDC, SMTP, iCalendar)
- Source code and CI live on GitHub; the application and its data run on the organization's own infrastructure

## Consequences

- No SDK or package that calls a cloud service (Azure, AWS, Google, Firebase...). Client libraries for standard protocols such as `AWSSDK.S3` are allowed when they only point at internal S3 storage
- The organization handles backups, monitoring and patching itself (TS-14, TS-15)
- Production should run Docker Engine or Podman on Linux; Docker Desktop needs a paid licence for large organizations
