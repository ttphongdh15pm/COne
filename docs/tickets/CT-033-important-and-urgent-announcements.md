---
id: CT-033
title: "Mark announcements as Important / Urgent"
epic: EP-03
type: Story
priority: P0
points: 8
status: done
depends_on: [CT-030, CT-080]
urs: [FR-26]
spec: [TS-8, TS-11.4]
sprint: 4
---

# CT-033 · Mark announcements as Important / Urgent

## Description

As a Moderator, I want to mark the level of an announcement so that important ones are not missed.

## Acceptance criteria

- [x] 3 levels: Normal / Important / Urgent
- [x] Important: orange label and border; Urgent: red label and border, with an icon
- [x] Important/Urgent posts appear above normal posts in the feed (after pinned posts)
- [x] Urgent posts always require read confirmation
- [ ] Urgent posts show a high-priority desktop toast; still sent when the user muted notifications or is in quiet hours (settled by the user on 2026-11-29). **Moved to CT-080** (no notification service yet)
- [x] Only Owners/Moderators may choose Urgent
- [x] Colour is not the only signal (text and icon too), for WCAG

## Implementation notes

- The user chose to do CT-033 before CT-080 (although `depends_on` lists CT-080); the toast part became a criterion of CT-080. The URS's open question 1: Urgent posts are **always sent** (recorded in TS-11.4; the user updates the URS).
- **Permissions**: Important needs `MarkImportant` (Owner/Moderator, or a Member in a channel where members may post); Urgent needs `MarkUrgent` (Owner/Moderator). Only checked when the level changes, so a moderator editing someone else's post keeps the existing level. Missing permission returns 403; an unknown value returns 400.
- **Urgent requires confirmation**: the domain turns on `RequiresReadConfirmation` when creating or switching to Urgent, and it cannot be turned off while Urgent; lowering the level keeps the confirmation (readers were already asked).
- **Feed**: pinned → Urgent → Important → the rest, newest first within each group.
- **Web**: a "Level" dropdown in the composer (Urgent only shown to Owners/Moderators); choosing Urgent locks the confirmation checkbox on. Post cards have an orange/red left border and a label with icon + text (WCAG 1.4.1).
- No migration needed (the `importance` column exists since `InitialSchema`).
- Main files: `Domain/Posts/Post.cs`, `Application/Posts/PostService.cs`, `Infrastructure/.../PostRepository.cs`, `Api/Endpoints/PostEndpoints.cs`, `Contracts/Posts/PostContracts.cs`, `Web/Components/Posts/PostCard.razor`, `Web/Components/Pages/Posts/PostComposer.razor`, `wwwroot/app.css`.
- Tests: `PostTests` (domain), `PostImportanceTests` (Api), `PostPagesTests` (bUnit).
- Remaining manual check: label colour contrast on the real theme.

## Open questions

_None._
