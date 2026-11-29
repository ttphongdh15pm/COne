---
id: CT-000
title: "Verify that the repository skeleton builds and tests"
epic: EP-00
type: Tech
priority: P0
points: 2
status: in-progress
depends_on: []
urs: []
spec: [TS-3, TS-18]
sprint: null
---

# CT-000 · Verify that the repository skeleton builds and tests

## Description

The repository skeleton was written without a working `dotnet`, so it had never been built. First ticket: run it for real and make it green.

## Acceptance criteria

- [x] `dotnet restore`, `dotnet build`, `dotnet test` succeed without warnings
- [ ] Package versions in `Directory.Packages.props` are the latest stable versions compatible with .NET 10
- [ ] The desktop app opens its main window
- [ ] `docker compose -f deploy/compose.yaml -f deploy/compose.dev.yaml config` and `up` work; the same with `podman compose`
- [x] CI on GitHub Actions is green

## Implementation notes

Ran while writing the skeleton: `docker compose config -q` (dev, prod). Not yet run: `dotnet restore/build/test` (the skeleton environment had no .NET SDK or NuGet), images not pulled.
- 2026-11-28: **CI green** from commit `e9995d0`, still green at `2397fcb` (Linux, Windows, Compose + Trivy). Fixed:
  - NuGet audit errors (NU1902/NU1903): pinned `System.Security.Cryptography.Pkcs` 10.0.13; upgraded `Testcontainers.PostgreSql` 4.17.0 (pulls a patched SSH.NET); `Microsoft.AspNetCore.OpenApi` 10.0.15 brings a patched `Microsoft.OpenApi`
  - Version mismatches (NU1109): every Microsoft package to 10.0.15, Npgsql EF 10.0.4
  - `CS0618`: use the `PostgreSqlBuilder(image)` constructor
  - Avalonia 11.3.23, CommunityToolkit.Mvvm 8.4.2; GitHub Actions checkout v7, setup-dotnet v6, upload-artifact v7
  - `scripts/ci-run.sh` prints errors as annotations so they can be read on the public CI page
- Remaining (needs a real machine): open the desktop app and see the main window; `compose up` on Docker Desktop and Podman; review the test package versions (xunit, Shouldly, NetArchTest, coverlet).

## Open questions

_None._
