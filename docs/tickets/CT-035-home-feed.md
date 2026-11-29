---
id: CT-035
title: "Home feed across communities"
epic: EP-03
type: Story
priority: P1
points: 3
status: todo
depends_on: [CT-034]
urs: [FR-27]
spec: []
sprint: 7
---

# CT-035 · Home feed across communities

## Description

As a member, I want the home page to show the announcements of every community I belong to, so that I do not have to open each community. Split from CT-034 (the user chose to build the per-community feed first, on 2026-11-29).

## Acceptance criteria

- [ ] The home page shows published, unexpired posts from every community where I am an active member
- [ ] Same order as the community feed (Urgent → Important → the rest; pinned posts only take priority within their own community, to be settled)
- [ ] Each post shows its community's name and opens the post when clicked
- [ ] The "Important" filter and the badge of unread Important/Urgent posts on the home feed (FR-27)

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

## Open questions

1. Should a community's pinned posts go to the top of the home feed?
