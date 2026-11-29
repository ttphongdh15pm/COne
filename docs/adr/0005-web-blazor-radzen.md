# ADR-0005: The web version uses Blazor + Radzen and comes before the desktop app

- **Status:** Accepted (Blazor + Radzen, web first: decided by the user on 2026-11-28). Interactive Server render mode: Proposed
- **Date:** 2026-11-28
- **Ticket:** CT-016, CT-017

## Context

The user added a requirement for a web version, written in Blazor with the Radzen component library, built **web first, desktop later** (NFR-05). ADR-0002 (Avalonia for the desktop) still stands, but the desktop moves to priority 2.

## Render mode options

| Option | Pros | Cons |
| --- | --- | --- |
| **Interactive Server** | Pages open fast, no .NET download to the browser; code runs on the server, so easier to secure; suits an internal network | Each tab keeps a SignalR connection; a lost network means reconnecting; several instances need sticky sessions |
| Interactive WebAssembly | Works on a flaky network; lighter server | Heavy first load; code in the browser, so the Api must guard everything |
| Interactive Auto | Combines both | More complex, code runs in two places |

## Decision

- Project `COne.Web` (Blazor Web App, .NET 10), rendering **Interactive Server** for the whole app in the MVP.
- UI components from **Radzen.Blazor** (MIT, free, open source).
- The web talks to `COne.Api` over HTTP with the DTOs in `COne.Contracts`, like the desktop app; it does not reference Domain, Application or Infrastructure (an architecture test checks this).
- Translations come from the shared `COne.Localization` project for web and desktop.
- Caddy serves the web at `/`; the Api stays at `/api`, `/hubs`.

## Consequences

- Web sign-in follows the BFF model: `COne.Web` uses OIDC with Keycloak, keeps tokens on the server and attaches them when calling the Api (CT-017).
- Several `web` instances need sticky sessions in Caddy (`lb_policy cookie`).
- Realtime notifications: the web receives them through the Api's SignalR; browser notifications (Notification API) come in CT-081.
- Pages that must work on a weak network can move to WebAssembly later without changing the Api.
