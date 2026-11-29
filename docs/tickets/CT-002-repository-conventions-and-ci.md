---
id: CT-002
title: "Set up the repository, coding conventions and CI"
epic: EP-00
type: Tech
priority: P0
points: 3
status: in-progress
depends_on: [CT-001]
urs: []
spec: [TS-18]
sprint: null
---

# CT-002 · Set up the repository, coding conventions and CI

## Acceptance criteria

- [x] .NET monorepo: backend, worker, desktop app, tests, following the structure in `CLAUDE.md`
- [ ] Lint, format, pre-commit hook
- [x] CI runs build + tests + dependency security scanning on every pull request, on GitHub Actions
- [x] CI builds container images and scans them for vulnerabilities (Trivy)
- [x] Branch strategy and PR rules written down in `CONTRIBUTING.md`

## Implementation notes

The repository skeleton was set up on 2026-11-28: `.slnx` solution, `Directory.Build.props`, `.editorconfig`, CI `.github/workflows/ci.yml`, `CONTRIBUTING` replaced by `CLAUDE.md`. Remaining: verify it for real in CT-000, add SAST scanning if needed.

- 2026-11-28: Finished the repository structure, `.editorconfig`, `Directory.Build.props` (warnings are errors), CI `.github/workflows/ci.yml`, Dependabot (blocks major upgrades). The branch rules `Features/` · `Bugfixes/` · `Improvements/` and PR rules are in `CLAUDE.md` instead of `CONTRIBUTING.md`.
- 2026-11-28: CI green on `main` (the NuGet audit acts as dependency scanning, Trivy scans images). Only remaining item: the pre-commit hook.

## Open questions

_None._
