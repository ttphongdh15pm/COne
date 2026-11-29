# ADR-0002: .NET 10 backend, Avalonia desktop client

- **Status:** Accepted. Client priority changed by ADR-0005: web first, desktop later
- **Date:** 2026-11-28
- **Ticket:** CT-001

## Context

The project owner chose a .NET 10 backend and prefers a desktop client written in C#. The repository is developed mostly by AI (Claude Code), so the technology must allow automated tests of the user interface too.

## Client options

| Option | Pros | Cons |
| --- | --- | --- |
| WPF | Well documented, stable | Windows only; automated UI tests are hard |
| WinUI 3 | Modern Windows look | Windows only; complex packaging; UI tests are hard |
| .NET MAUI | Could be shared with mobile later | Desktop support weaker than the other options |
| **Avalonia UI 11** | Runs on Windows, macOS, Linux; headless tests run in CI | Less documentation than WPF |

## Decision

- Backend: ASP.NET Core on .NET 10 (LTS), EF Core + PostgreSQL
- Client: Avalonia UI 11 + CommunityToolkit.Mvvm, MVVM with compiled bindings
- Layered architecture Domain / Application / Infrastructure / Api, checked automatically by architecture tests

## Consequences

- UI tests use `Avalonia.Headless.XUnit` and run in CI without a display
- Moving to WPF later: keep the ViewModels, rewrite the Views
