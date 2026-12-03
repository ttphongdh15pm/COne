# CLAUDE.md

This repository is developed **mainly with Claude Code**. This file holds the working rules: read all of it before changing code.

## Project

**COne**: an app for announcements, documents and reminders per community (similar to MS Teams Community). The product name and namespace prefix is `COne`; "community" is a business concept, not the product name.

- Backend: **.NET 10**, ASP.NET Core, EF Core + PostgreSQL
- Clients: **(1) Web: Blazor + Radzen, built first**; (2) Avalonia UI desktop app (Windows first), built later (ADR-0005); no mobile yet
- Deployment: **self-hosted containers** (Docker or Podman), **no cloud services**
- Source and CI: GitHub, GitHub Actions

## Sources of truth

| Question | Document | Who may edit |
| --- | --- | --- |
| **What** to build? | `docs/URS.md` | The user only. Claude does not edit it |
| **How** to build it? | `docs/TECH_SPEC.md` (sections `TS-x`), `docs/adr/` | Claude, when there is a new technical decision; say so in the PR |
| What **next**? | `docs/tickets/CT-*.md` | Claude updates `status`, ticks criteria, writes "Implementation notes" |
| How does the infrastructure run? | `deploy/compose*.yaml` | The files in the repo win if they differ from the spec |

**When documents contradict each other, or a ticket lacks the information to do it right: stop, write it under "Open questions" in the ticket, set `status: blocked` and ask the user.** Do not guess business requirements.

## Commands

```bash
# Build, format, test (from the repository root)
dotnet restore
dotnet build
dotnet format --verify-no-changes           # CI runs this; fix with: dotnet format
dotnet test --filter "Category!=Integration"  # fast, no Docker needed
dotnet test                                    # full, needs Docker/Podman for Testcontainers
node --experimental-detect-module --test tests/js/*.test.js   # browser helper logic (CI runs this)

# Run locally
dotnet run --project src/COne.Api        # http://localhost:5080
dotnet run --project src/COne.Web        # http://localhost:5090
dotnet run --project src/COne.Desktop

# Container stack (run in deploy/). First time: ../scripts/init-secrets.sh (or .ps1 on Windows)
docker compose -f compose.yaml -f compose.dev.yaml up -d
podman compose -f compose.yaml -f compose.dev.yaml up -d
docker compose -f compose.yaml -f compose.dev.yaml config -q   # validate the compose files

# EF Core migration (PascalCase name, EF adds a timestamp prefix; e.g. AddBookmarks)
dotnet ef migrations add <Name> --project src/COne.Infrastructure --startup-project src/COne.Api --output-dir Persistence/Migrations
# Without a local .NET SDK: write the name in .github/requests/ef-migration.txt and push to main;
# the "EF migration" workflow generates the migration and commits it (then git pull).
```

## Structure and dependency rules

```
src/
  COne.Domain/          Entities, value objects, business rules. Depends on nothing.
  COne.Application/     Use cases, interfaces (ports). Depends on Domain only.
  COne.Infrastructure/  EF Core, S3 storage, search, email... Implements Application's ports.
  COne.Contracts/       DTOs shared by Api, Web and Desktop. Depends on nothing.
  COne.Localization/    Shared translations (Strings.resx, Strings.vi.resx). Depends on nothing.
  COne.Api/             ASP.NET Core: endpoints, SignalR hub, auth.
  COne.Worker/          Background jobs (Hangfire, CT-006).
  COne.Web/             Blazor Web App + Radzen (priority 1). Talks to the Api only over HTTP + Contracts.
  COne.Desktop/         Avalonia (priority 2). Talks to the server only over HTTP/SignalR + Contracts.
tests/
  COne.Domain.Tests/          Domain unit tests
  COne.Architecture.Tests/    Checks the dependency rules above (NetArchTest)
  COne.Api.IntegrationTests/  WebApplicationFactory + Testcontainers (real PostgreSQL)
  COne.Web.Tests/             Component tests (bUnit) + HTTP tests (WebApplicationFactory)
  COne.Localization.Tests/    Blocks missing translations
  COne.Desktop.Tests/         ViewModel tests + headless UI tests (Avalonia.Headless.XUnit)
  js/                         node --test for browser helpers in src/COne.Web/wwwroot/js
deploy/   compose, Caddyfile, database init scripts
docs/     URS, spec, ADRs, tickets
```

`COne.Architecture.Tests` blocks dependency rule violations. **Never change or delete a rule to make a test pass; fix the design.**

## Working on a ticket

Use `/implement CT-xxx`. Steps:

1. **Read** the ticket file, the `spec` and `urs` sections it references, and the related code.
2. **Check** that every ticket in `depends_on` is `done`. If not, stop and report.
3. **Create a branch** from `main` following "Git and PRs" below. Set `status: in-progress`.
4. **Plan** briefly (files to change, tests to write, risks) under "Implementation notes". Tickets of 8 points or more: propose a split first.
5. **Write tests first** from the acceptance criteria: each criterion has at least one test, or a note on why it can only be checked by hand.
6. **Write code** until the tests pass. Small changes, step by step.
7. **Verify**: `dotnet format`, `dotnet build` (0 warnings), `dotnet test`. When `deploy/` changes, also run `compose config -q`.
8. **Self-review** with the `code-reviewer` subagent, then `acceptance-checker`. Fix every Blocker/Major finding.
9. **Update docs**: tick the criteria met, set `status: review`, list changed files. For a new technical decision, update `TECH_SPEC.md` or add an ADR (`/adr`).
10. **Commit and open a PR** (see below). Set `status: done` only after the user merges.

## Code conventions

**General**
- **Everything is written in English**: code, identifiers, comments, test data, commit messages, and all documents (`docs/`, tickets, ADRs, `README.md`, `.claude/`). The only Vietnamese is in `Strings.vi.resx`, in `docs/URS.md` until the user translates it, and in test data that is about Vietnamese text (diacritics, file names, translations).
- User-facing text: **only in the translation files** (`src/COne.Localization/Resources/Strings.resx` English, `Strings.vi.resx` Vietnamese), shared by web and desktop. Every new key must exist in every file, or `COne.Localization.Tests` fails. See TS-22.
- Nullable enabled, warnings are errors. No `#pragma warning disable` or `!` (null-forgiving) to hide errors, unless a comment explains why.
- File-scoped namespaces, `_camelCase` for private fields, `PascalCase` for static readonly fields and constants.
- Every I/O method is `async` and takes a `CancellationToken`.
- **Time**: inject `TimeProvider`; never call `DateTime.Now`/`UtcNow`. Store UTC (`timestamptz`), convert time zones in the client.
- Ids: `Guid.CreateVersion7()` (already built into `Entity`).
- Logging: `[LoggerMessage]` (source generator). Never log tokens, passwords or file contents.
- New packages: add the version to `Directory.Packages.props` and give the reason in the PR. Prefer maintained open-source libraries.

**Domain**
- Entities have `private` setters and are created through factory methods that check invariants. Business rules cite the URS code in a comment (for example `// FR-26`).

**Api**
- One file per feature, `Endpoints/<Feature>Endpoints.cs`, with `Map<Feature>Endpoints()` and `MapGroup`, following `MetaEndpoints`.
- Errors return `ProblemDetails`. Every endpoint has explicit authorization; `AllowAnonymous` only for health/meta.
- Endpoints inside a community: the route has `{communityId:guid}` and `.RequireCommunityPermission(CommunityPermission.X)`; get the user with `HttpContext.GetCurrentUser()`. Never check roles by hand in a handler (TS-6.3).
- Requests and responses are records in `COne.Contracts`.

**Data**
- EF configuration with `IEntityTypeConfiguration<T>` in `Infrastructure/Persistence/Configurations`. Table and column names in `snake_case`.
- **Never change a migration that is merged into `main`**; add a new migration.
- Soft delete (`deleted_at`) for posts, documents, events and comments (TS-7.2).

**Web** (TS-23)
- Use Radzen components before writing your own; style with `rz-*` classes and theme variables.
- Components only display; business logic lives in the Api. Call the Api through the typed `HttpClient` + DTOs in `COne.Contracts`.
- Display text: `@T["Key"]`. Every new component or page has a bUnit test.

**Desktop** (after web)
- MVVM with CommunityToolkit.Mvvm. ViewModels never reference `Avalonia.Controls` (an architecture test blocks it).
- Compiled bindings: every view declares `x:DataType`.
- Code-behind only has `InitializeComponent` and pure UI handling (focus, animation).
- Text in XAML uses `{l:Tr Key}`; ViewModels use `Localizer["Key"]` and listen to `CultureChanged`. Never write display text directly in code.
- Every new screen has at least one headless test (`[AvaloniaFact]`).

**Tests**
- Test names: `Method_or_behavior_condition_result`, with Shouldly.
- Tests that need Docker get `[Trait("Category", "Integration")]`.
- Never delete, skip (`Skip`) or loosen a test to get a green build.

## Git and PRs

- Branch name: `<Type>/CT-xxx-<short-slug>`, for example `Features/CT-030-announcement-composer`. Type is one of:

  | Type | When |
  | --- | --- |
  | `Features/` | A new feature for users (usually a `type: Story` ticket) |
  | `Bugfixes/` | A bug fix |
  | `Improvements/` | Improvements without new features: technical, infrastructure, performance, refactoring, CI, docs (usually `Tech`, `NFR`) |

  Capitalize exactly as in the table (`Features`, not `features`): Windows and macOS are case-insensitive and the two spellings would collide. `<short-slug>` is lower case, joined with `-`. A bug fix without a ticket: `Bugfixes/<short-slug>`, describing the bug in the PR.
- Never commit straight to `main`, never `push --force` to `main`.
- Conventional Commits with the ticket code: `feat(CT-030): add announcement composer`.
- PR title `CT-xxx: <ticket title>`; fill in `.github/pull_request_template.md` completely.
- One ticket per PR. Other work you notice goes under "Open questions" or into a proposed new ticket, not into the same PR.

## Never

- Add cloud services or SDKs (Azure, AWS, Google, Firebase, SaaS...). Clients for standard protocols pointed at internal services are fine (see ADR-0001).
- Commit secrets, files in `deploy/secrets/`, `deploy/.env`, certificates.
- Disable analyzers or architecture tests, or change `Directory.Build.props`, to hide errors.
- Edit `docs/URS.md`.
- Mark a `Non-tech` ticket `done` (people do those).
- Run data-deleting commands (`docker volume rm`, `DROP DATABASE`...) without the user's consent.

## Current status

Updated 2026-12-03:

- **Priority: web first, desktop later** (ADR-0005). Desktop tickets CT-014, CT-015 moved to sprint 9.
- Core database (CT-004) and the `InitialSchema` migration exist; the ERD still awaits the user's review (TS-7.1b).
- Localization: shared `COne.Localization`; the web switches language by cookie, the desktop switches while running.
- Done: CT-005 (S3 file storage), CT-006 (Hangfire background jobs), CT-011 (permissions), CT-020 (communities), CT-021 (channels), CT-022 (members), CT-030 (compose and publish announcements), CT-031 (scheduling, pinning, expiry), CT-032 (read confirmation, statistics), CT-033 (Important/Urgent; the toast moved to CT-080), CT-034 (Important filter, unread badge), CT-041 (emoji picker, `:name:`, bundled emoji font; browser checks by hand remain), CT-042 (comment formatting, automatic links, title previews with SSRF protection), CT-070 (threaded comments, @mentions, turning comments off, realtime), CT-071 (emoji reactions on posts and comments), CT-072 (personal bookmarks, Saved page). Nearly done: CT-040 (editor; keyboard shortcuts still to check by hand). In review: CT-080 (notification pipeline: in-app, email with digest, Valkey backplane; manual checks with `compose up` remain), CT-104 (virus scanning with ClamAV: downloads only after a clean scan; manual checks with `compose up` remain), CT-100 (reports and the moderators' queue), CT-035 (home feed across communities), CT-013 (user administration through the Keycloak admin API; existing installs need the `cone-api-admin` client, see deploy/keycloak/README.md), CT-109 (accessibility on the web: automatic checks and fixes; contrast of the theme, keyboard walk-through and screen readers remain by hand; desktop part waits for CT-014), CT-111 (security headers, TLS 1.2/1.3, least-privilege containers; CI starts the whole stack and checks them; CSP in a real browser and Podman remain by hand). CT-106 was split into CT-111, CT-112 (scans in CI) and CT-113 (OWASP review). In progress: CT-000, CT-001, CT-002, CT-004 (ERD review), CT-009, CT-010, CT-016, CT-017, CT-108 (mostly only manual checks with `compose up` remain).
- Reading CI results: `scripts/ci-run.sh` prints errors as annotations on the run page.
