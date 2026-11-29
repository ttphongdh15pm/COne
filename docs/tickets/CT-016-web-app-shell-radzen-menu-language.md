---
id: CT-016
title: "Web app shell: Radzen layout, menu, language switch"
epic: EP-01
type: Story
priority: P0
points: 5
status: in-progress
depends_on: [CT-002]
urs: [NFR-05, NFR-07]
spec: [TS-23, TS-22, TS-5]
sprint: 2
---

# CT-016 · Web app shell: Radzen layout, menu, language switch

## Description

As a user, I want to open COne in a browser, see a menu of the main sections and switch between Vietnamese and English.

## Acceptance criteria

- [x] Project `COne.Web` (Blazor Web App, Interactive Server) with Radzen components
- [x] Layout with a header, a collapsible sidebar, menu: Feed, Communities, Calendar, Documents, Saved, Settings
- [x] Language switch in the header; the whole page changes; the choice is remembered in a cookie; Vietnamese by default
- [x] The redirect after switching language only goes to local paths (blocks open redirects)
- [x] Translations shared with the desktop app (`COne.Localization`)
- [x] Container `web` in compose, served by Caddy at `/`
- [x] bUnit tests for the menu, HTTP tests for the language switch; architecture test: the web does not reference Domain/Application/Infrastructure
- [ ] Displays well on Chrome, Edge, Firefox, Safari, screens from 768px

## Implementation notes

- 2026-11-28: Code done, CI green at `8e7be1a` (build, tests, `web` image passes Trivy): `src/COne.Web`, `src/COne.Localization`, `tests/COne.Web.Tests`, `tests/COne.Localization.Tests`, service `web` in `deploy/compose.yaml`, Caddy's default `handle` points to `web`.
- Remaining: manual checks in the browsers (MANUAL).

## Open questions

_None._
