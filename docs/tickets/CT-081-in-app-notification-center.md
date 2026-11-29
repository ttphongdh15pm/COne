---
id: CT-081
title: "In-app notification center"
epic: EP-08
type: Story
priority: P0
points: 5
status: todo
depends_on: [CT-080]
urs: [FR-60]
spec: [TS-11.1]
sprint: 3
---

# CT-081 · In-app notification center

## Acceptance criteria

- [ ] A bell icon with a badge counting unread notifications, updated in realtime
- [ ] The notification list; clicking one opens the right content (the right screen in the desktop app)
- [ ] Mark one or all as read; marking read goes through `Notification.MarkRead`, which sets the in-app delivery to `Opened` (CT-080 delivery status)
- [ ] Live new notifications from the hub event `Notification` (`NotificationEvent`, CT-080), texts from `NotificationTexts` in the reader's language

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
