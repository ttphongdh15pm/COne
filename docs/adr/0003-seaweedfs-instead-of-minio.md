# ADR-0003: File storage with SeaweedFS through the S3 API, not MinIO

- **Status:** Proposed
- **Date:** 2026-11-28
- **Ticket:** CT-005

## Context

The original spec chose MinIO. MinIO stopped publishing community Docker images in 10/2025, moved to maintenance mode (12/2025) and archived its repository (2/2026).

## Options

| Option | Pros | Cons |
| --- | --- | --- |
| MinIO (self-built or a fork) | Familiar, well documented | No longer officially maintained |
| **SeaweedFS** | Apache 2.0, official images, S3 API support | More complex to configure when distributed |
| Garage | Light, easy to run | Fewer S3 features |

## Decision

Use SeaweedFS (`server -s3`). The code depends only on the S3 API through an interface in Application, so changing the store needs no change to business code.

## Consequences

- Integration tests run SeaweedFS with Testcontainers
- To be confirmed while doing CT-005
