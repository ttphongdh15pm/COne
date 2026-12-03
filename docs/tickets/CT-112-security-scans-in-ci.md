---
id: CT-112
title: "Run security scans in CI"
epic: EP-11
type: NFR
priority: P0
points: 2
status: todo
depends_on: []
depends_note: "Split from CT-106 (approved by the user on 2026-12-03)"
urs: [NFR-01]
spec: [TS-16]
sprint: 8
---

# CT-112 · Run security scans in CI

## Description

As the team, we want every push scanned for insecure code and vulnerable dependencies, so that known problems are caught before they reach a release.

## Acceptance criteria

- [ ] SAST in CI: CodeQL for C# and JavaScript on every push to `main` and on pull requests; findings visible on the repository's Security tab
- [ ] Dependency check in CI: the build fails when a NuGet or npm dependency has a known High or Critical vulnerability
- [ ] Trivy scans the third-party images in the compose files as well as COne's own; no Critical findings left (or each one recorded with a reason and a date to look again)

## Technical notes

TS-16. GitHub Actions and CodeQL are part of the existing GitHub setup; nothing runs outside it.

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
