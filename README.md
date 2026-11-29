# COne

**COne** is an app for announcements, documents and reminders per community, similar to MS Teams Community.

- **Backend:** .NET 10 (ASP.NET Core, EF Core, PostgreSQL)
- **Clients:** web app (Blazor + Radzen) first, then an Avalonia UI desktop app (Windows first)
- **Deployment:** self-hosted containers on Docker or Podman, no cloud services

The repository is built to be developed with **Claude Code**: the working rules are in [`CLAUDE.md`](CLAUDE.md), requirements and plans in [`docs/`](docs/).

## Documents

| Document | Content |
| --- | --- |
| [`docs/URS.md`](docs/URS.md) | Business requirements |
| [`docs/TECH_SPEC.md`](docs/TECH_SPEC.md) | Technical specification |
| [`docs/adr/`](docs/adr/) | Architecture decisions |
| [`docs/runbook.md`](docs/runbook.md) | Operations |
| [`docs/tickets/`](docs/tickets/README.md) | Tickets, one file each, status in the frontmatter |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Docker Desktop **or** Podman / Podman Desktop
- Git, [GitHub CLI](https://cli.github.com/) (`gh`)
- [Claude Code](https://docs.claude.com/en/docs/claude-code/overview)

## First run

```bash
# 1. Create secrets for the local environment (Windows: .\scripts\init-secrets.ps1)
./scripts/init-secrets.sh

# 2. Start the container stack
cd deploy
docker compose -f compose.yaml -f compose.dev.yaml up -d      # or: podman compose ...
cd ..

# 3. Build, test, run
dotnet build
dotnet test
dotnet run --project src/COne.Api
dotnet run --project src/COne.Web
dotnet run --project src/COne.Desktop
```

Mailpit (test email): http://localhost:8025 · Keycloak: https://localhost:8443/auth

## Working with Claude Code

```bash
claude                      # open Claude Code at the repository root
```

| Command | What it does |
| --- | --- |
| `/next-ticket` | Suggests the next ticket (from `depends_on`, sprint, priority) |
| `/implement CT-000` | Does a whole ticket: branch, tests, code, review, ticket update, PR |
| `/review` | Reviews the current branch with the `code-reviewer` subagent |
| `/adr <title>` | Records an architecture decision |
| `/new-ticket <description>` | Drafts a new ticket |

**Start with `/implement CT-000`**: the repository skeleton was written without a working `dotnet`, so this ticket runs the real build and tests for the first time and makes them green.

### Safeguards for AI-written code

- `TreatWarningsAsErrors` + analyzers + `dotnet format --verify-no-changes` in CI
- Architecture tests (`COne.Architecture.Tests`) block layering violations
- Headless UI tests for the desktop app, runnable in CI
- Two independent checking subagents: `code-reviewer` and `acceptance-checker`
- `.claude/settings.json`: allows build/test commands, asks before push/creating PRs/adding packages/editing the URS, forbids force push, reading secrets and deleting volumes
- Turn on **branch protection** for `main` on GitHub: require PRs, green CI, at least one approval
