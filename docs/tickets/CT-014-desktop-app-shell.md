---
id: CT-014
title: "Desktop app shell: sign-in, navigation, system tray"
epic: EP-01
type: Story
priority: P1
points: 8
status: todo
depends_on: [CT-010, CT-016]
urs: [NFR-05]
spec: [TS-21, TS-6.1]
sprint: 9
---

# CT-014 · Desktop app shell: sign-in, navigation, system tray

## Description

As a user, I want to open the app, sign in once and move between the main screens.

## Acceptance criteria

- [ ] Sign-in through the system browser (PKCE + loopback redirect, client `cone-desktop`); later sign-ins use the refresh token automatically
- [ ] The refresh token is stored encrypted (DPAPI on Windows)
- [ ] Navigation bar: Feed, Communities, Calendar, Documents, Saved, Settings
- [ ] Closing the window minimizes the app to the system tray, still receiving notifications; option to start with Windows
- [ ] SignalR reconnects by itself after a network loss and shows a "Disconnected" status
- [ ] New notifications (CT-080 `notification` hub event) show an operating system toast; `High` priority (urgent posts) shows a high-priority toast even when notifications are muted or in quiet hours (TS-11.4)
- [ ] Headless tests for navigation and the sign-in ViewModel

## Implementation notes

- 2026-11-28: Moved to priority 2 (sprint 9): web first, desktop later (ADR-0005, NFR-05).
- 2026-11-29: The toast and tray criterion moved here from CT-080 (the user's decision); CT-080 delivers the hub event.
- 2026-11-30: The hub client must connect with WebSockets and `SkipNegotiation = true`, like the web (ADR-0007), so it works with several api replicas.

## Open questions

_None._
