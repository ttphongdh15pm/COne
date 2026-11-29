---
id: CT-080
title: "Multi-channel notification service"
epic: EP-08
type: Tech
priority: P0
points: 8
status: todo
depends_on: [CT-006]
urs: [FR-60, NFR-03]
spec: [TS-11]
sprint: 3
---

# CT-080 · Multi-channel notification service

## Description

A central service that receives events (new posts, reminders, mentions...) and delivers them as desktop toasts (SignalR), email and in-app notifications.

## Acceptance criteria

- [ ] Notification templates per event type, multilingual
- [ ] Realtime notifications over SignalR; several `api` replicas use the Redis backplane
- [ ] The desktop app shows operating system toasts and runs in the system tray
- [ ] Email through the internal SMTP (Mailpit in Dev), with unsubscribe links per type
- [ ] Many small notifications are batched to avoid noise
- [ ] Delivery status stored per person: pending / sent / failed / opened
- [ ] Retries and dead-lettering per CT-006
- [ ] Urgent posts (CT-033): high-priority toasts, sent even when the user muted notifications or is in quiet hours (TS-11.4)

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

_None._
