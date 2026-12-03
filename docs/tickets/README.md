# Tickets

Each ticket is a file `CT-<number>-<slug>.md`. **The status lives in each file's frontmatter** (`status:`), not in the table below, so the two cannot drift apart.

## Conventions

| Field | Values |
| --- | --- |
| `type` | `Story` (visible to users), `Tech` (technical, infrastructure), `NFR` (non-functional), `Non-tech` (BA, UX, legal, training, operations) |
| `priority` | `P0` required for the MVP · `P1` should be in the MVP · `P2` phase 2 |
| `points` | Story points (1, 2, 3, 5, 8, 13). Tickets of 8–13 points should be split when started |
| `status` | `todo` → `in-progress` → `review` → `done`; or `blocked` (reason under Open questions) |
| `depends_on` | Tickets that must be `done` first |
| `urs` | Requirement codes in `docs/URS.md` |
| `spec` | Specification sections in `docs/TECH_SPEC.md` |
| `sprint` | Proposed sprint (2 weeks per sprint) |

`Non-tech` tickets are done by people; Claude only helps write documents and never marks them `done`.

## Definition of Done (every technical ticket)

- [ ] Every acceptance criterion is ticked, each with at least one test proving it (or a written manual check)
- [ ] `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test` all green, no warnings
- [ ] Architecture tests (`COne.Architecture.Tests`) green
- [ ] Permissions checked for every new API (no permission → 403)
- [ ] Audit log entries for create/update/delete actions
- [ ] Display strings in Vietnamese and English
- [ ] Works on the web (Chrome, Edge, Firefox, Safari); for features in the desktop app: works on Windows 10/11
- [ ] Runs with `docker compose` and `podman compose`
- [ ] `docs/TECH_SPEC.md` / ADRs updated for new technical decisions
- [ ] PR reviewed (`code-reviewer` subagent + a person)

## Epic overview

| Epic | Name | Tickets | Total points |
| --- | --- | --- | --- |
| EP-00 | Platform & infrastructure | 11 | 60 |
| EP-01 | Authentication, permissions, web & desktop app | 8 | 47 |
| EP-02 | Communities & channels | 3 | 13 |
| EP-03 | Announcements | 6 | 32 |
| EP-04 | Editor, formatting & emoji | 3 | 16 |
| EP-05 | Documents | 4 | 23 |
| EP-06 | Calendar & reminders | 6 | 37 |
| EP-07 | Interaction | 3 | 13 |
| EP-08 | Notifications | 3 | 18 |
| EP-09 | Search | 2 | 10 |
| EP-10 | Administration & compliance | 4 | 18 |
| EP-11 | Non-functional (NFR) | 9 | 32 |
| EP-12 | Non-technical | 9 | 31 |
| **Total** | | **71** | **350** |

## Ticket list

| Code | Title | Epic | Type | Priority | Points | Sprint |
| --- | --- | --- | --- | --- | --- | --- |
| [CT-000](CT-000-verify-repo-skeleton-build-and-tests.md) | Verify that the repository skeleton builds and tests | EP-00 | Tech | P0 | 2 | None |
| [CT-001](CT-001-overall-architecture-and-tech-stack.md) | Design the overall architecture and settle the tech stack | EP-00 | Tech | P0 | 5 | None |
| [CT-002](CT-002-repository-conventions-and-ci.md) | Set up the repository, coding conventions and CI | EP-00 | Tech | P0 | 3 | None |
| [CT-003](CT-003-dev-staging-production-and-cd.md) | Dev / Staging / Production environments and CD | EP-00 | Tech | P0 | 5 | 1 |
| [CT-004](CT-004-core-database-design.md) | Design the core database | EP-00 | Tech | P0 | 5 | 1 |
| [CT-005](CT-005-file-storage-service.md) | File storage service | EP-00 | Tech | P0 | 5 | 1 |
| [CT-006](CT-006-queue-and-job-scheduler.md) | Queue and job scheduler | EP-00 | Tech | P0 | 5 | 1 |
| [CT-007](CT-007-logging-monitoring-alerts.md) | Logging, monitoring, alerts | EP-00 | Tech | P0 | 5 | 1 |
| [CT-008](CT-008-backup-and-restore.md) | Backup and restore | EP-00 | Tech | P0 | 4 | 1 |
| [CT-009](CT-009-compose-on-docker-and-podman.md) | Compose files that run on Docker and Podman | EP-00 | Tech | P0 | 8 | 1 |
| [CT-010](CT-010-sso-sign-in-with-keycloak.md) | SSO sign-in through Keycloak | EP-01 | Story | P0 | 8 | 2 |
| [CT-011](CT-011-community-and-channel-rbac.md) | RBAC permission model per community/channel | EP-01 | Tech | P0 | 8 | 2 |
| [CT-012](CT-012-profile-language-time-zone.md) | Personal profile, language, time zone | EP-01 | Story | P1 | 3 | 7 |
| [CT-013](CT-013-user-administration-page.md) | User administration page (Admin) | EP-01 | Story | P1 | 2 | 7 |
| [CT-014](CT-014-desktop-app-shell.md) | Desktop app shell: sign-in, navigation, system tray | EP-01 | Story | P1 | 8 | 9 |
| [CT-015](CT-015-desktop-installer-and-auto-update.md) | Desktop app installer and self-update | EP-01 | Tech | P1 | 5 | 9 |
| [CT-016](CT-016-web-app-shell-radzen-menu-language.md) | Web app shell: Radzen layout, menu, language switch | EP-01 | Story | P0 | 5 | 2 |
| [CT-017](CT-017-web-sign-in-and-api-calls.md) | Web sign-in through Keycloak and Api calls | EP-01 | Story | P0 | 8 | 2 |
| [CT-020](CT-020-create-and-configure-community.md) | Create and configure a community | EP-02 | Story | P0 | 5 | 2 |
| [CT-021](CT-021-channels-in-a-community.md) | Channels in a community | EP-02 | Story | P0 | 3 | 2 |
| [CT-022](CT-022-member-management.md) | Member management | EP-02 | Story | P0 | 5 | 2 |
| [CT-030](CT-030-compose-and-publish-announcements.md) | Compose and publish announcements | EP-03 | Story | P0 | 8 | 3 |
| [CT-031](CT-031-scheduling-pinning-expiry.md) | Scheduled publishing, pinning, expiry date | EP-03 | Story | P0 | 5 | 4 |
| [CT-032](CT-032-read-confirmation-and-statistics.md) | Read confirmation and reader statistics | EP-03 | Story | P0 | 5 | 4 |
| [CT-033](CT-033-important-and-urgent-announcements.md) | Mark announcements as Important / Urgent | EP-03 | Story | P0 | 8 | 4 |
| [CT-034](CT-034-important-announcements-filter.md) | Filter important announcements | EP-03 | Story | P1 | 3 | 7 |
| [CT-035](CT-035-home-feed.md) | Home feed across communities | EP-03 | Story | P1 | 3 | 7 |
| [CT-040](CT-040-shared-rich-text-editor.md) | Shared rich text editor component | EP-04 | Tech | P0 | 8 | 3 |
| [CT-041](CT-041-emoji-picker-and-shortcodes.md) | Emoji picker and quick typing | EP-04 | Story | P0 | 5 | 3 |
| [CT-042](CT-042-basic-formatting-in-comments.md) | Basic formatting in comments | EP-04 | Story | P1 | 3 | 7 |
| [CT-050](CT-050-upload-preview-download-documents.md) | Upload, preview and download documents | EP-05 | Story | P0 | 8 | 4 |
| [CT-051](CT-051-folders-tags-metadata.md) | Folders, tags, metadata | EP-05 | Story | P0 | 5 | 5 |
| [CT-052](CT-052-document-permissions-and-share-links.md) | Document permissions and share links | EP-05 | Story | P0 | 5 | 5 |
| [CT-053](CT-053-attach-documents-from-library.md) | Attach documents from the library to posts/events | EP-05 | Story | P1 | 5 | 7 |
| [CT-060](CT-060-community-events.md) | Create events for a community | EP-06 | Story | P0 | 5 | 5 |
| [CT-061](CT-061-recurring-events.md) | Recurring events | EP-06 | Story | P0 | 8 | 5 |
| [CT-062](CT-062-multi-point-reminders.md) | Reminders at several points in time | EP-06 | Story | P0 | 8 | 6 |
| [CT-063](CT-063-rsvp-and-reminding-non-responders.md) | RSVP and reminding people who have not answered | EP-06 | Story | P0 | 5 | 6 |
| [CT-064](CT-064-calendar-views.md) | Calendar views | EP-06 | Story | P0 | 8 | 6 |
| [CT-065](CT-065-edit-move-cancel-events-and-export.md) | Edit, move and cancel events, export .ics | EP-06 | Story | P0 | 3 | 6 |
| [CT-070](CT-070-threaded-comments-and-mentions.md) | Threaded comments and @mentions | EP-07 | Story | P0 | 5 | 6 |
| [CT-071](CT-071-emoji-reactions.md) | Emoji reactions | EP-07 | Story | P0 | 3 | 6 |
| [CT-072](CT-072-personal-bookmarks.md) | Personal bookmarks for important posts | EP-07 | Story | P1 | 5 | 7 |
| [CT-080](CT-080-multi-channel-notification-service.md) | Multi-channel notification service | EP-08 | Tech | P0 | 8 | 3 |
| [CT-081](CT-081-in-app-notification-center.md) | In-app notification center | EP-08 | Story | P0 | 5 | 3 |
| [CT-082](CT-082-user-notification-settings.md) | User notification settings | EP-08 | Story | P0 | 5 | 5 |
| [CT-090](CT-090-search-index-infrastructure.md) | Search index infrastructure | EP-09 | Tech | P0 | 5 | 7 |
| [CT-091](CT-091-search-ui-and-filters.md) | Search screen and filters | EP-09 | Story | P0 | 5 | 7 |
| [CT-100](CT-100-content-moderation-and-reports.md) | Content moderation and abuse reports | EP-10 | Story | P0 | 5 | 7 |
| [CT-101](CT-101-load-figures-and-performance-targets.md) | Settle load figures and performance targets | EP-11 | NFR | P0 | 2 | None |
| [CT-102](CT-102-audit-log.md) | Audit log | EP-10 | Tech | P0 | 5 | 2 |
| [CT-103](CT-103-send-rate-limits.md) | Sending rate limits (anti-spam) | EP-10 | Tech | P0 | 3 | 7 |
| [CT-104](CT-104-virus-scanning-uploads.md) | Virus scanning for uploaded files | EP-11 | NFR | P0 | 5 | 4 |
| [CT-105](CT-105-system-settings-page.md) | System settings page (Admin) | EP-10 | Story | P1 | 5 | 7 |
| [CT-106](CT-106-security-testing.md) | Security testing (DAST on Staging, penetration test) | EP-11 | NFR | P0 | 3 | 8 |
| [CT-107](CT-107-load-testing.md) | Load testing | EP-11 | NFR | P0 | 5 | 8 |
| [CT-108](CT-108-internationalization.md) | Internationalization (i18n) | EP-11 | NFR | P0 | 3 | 1 |
| [CT-109](CT-109-accessibility-wcag-2-1.md) | Accessibility (WCAG 2.1 AA) | EP-11 | NFR | P1 | 6 | 8 |
| [CT-111](CT-111-security-hardening-headers-and-containers.md) | Harden the proxy and the containers | EP-11 | NFR | P0 | 3 | 8 |
| [CT-112](CT-112-security-scans-in-ci.md) | Run security scans in CI | EP-11 | NFR | P0 | 2 | 8 |
| [CT-113](CT-113-owasp-top-10-review-and-authorization-tests.md) | Review against the OWASP Top 10 and test authorization everywhere | EP-11 | NFR | P0 | 3 | 8 |
| [CT-110](CT-110-microservices-architecture-evaluation.md) | Evaluate splitting the backend into microservices run with docker compose | EP-00 | Tech | P2 | 13 | None |
| [CT-120](CT-120-finalize-urs-and-permission-matrix.md) | Finalize the URS and the permission matrix | EP-12 | Non-tech | P0 | 3 | None |
| [CT-121](CT-121-ux-ui-and-design-system.md) | UX/UI design and design system | EP-12 | Non-tech | P0 | 8 | None |
| [CT-122](CT-122-privacy-and-data-protection-policy.md) | Privacy and data protection policy | EP-12 | Non-tech | P0 | 3 | None |
| [CT-123](CT-123-community-content-rules.md) | Community content rules | EP-12 | Non-tech | P1 | 2 | 7 |
| [CT-124](CT-124-test-plan-and-uat.md) | Test plan and UAT | EP-12 | Non-tech | P0 | 5 | 8 |
| [CT-125](CT-125-user-guide.md) | User guide | EP-12 | Non-tech | P1 | 3 | 8 |
| [CT-126](CT-126-owner-moderator-training.md) | Owner/Moderator training | EP-12 | Non-tech | P1 | 2 | 7 |
| [CT-127](CT-127-launch-and-communication-plan.md) | Rollout and launch communication plan | EP-12 | Non-tech | P0 | 3 | 8 |
| [CT-128](CT-128-support-and-operations-process.md) | Support and operations process after go-live | EP-12 | Non-tech | P1 | 2 | 8 |

## Proposed order

| Sprint (2 weeks) | Focus | Main tickets |
| --- | --- | --- |
| Sprint 0 | Preparation | CT-000, CT-001, CT-002, CT-101, CT-120, CT-121, CT-122 |
| Sprint 1 | Infrastructure | CT-009, CT-003, CT-004, CT-005, CT-006, CT-007, CT-108 |
| Sprint 2 | Sign-in, web app, communities | CT-010, CT-011, CT-016, CT-017, CT-020, CT-021, CT-022, CT-102 |
| Sprint 3 | Editor, announcements | CT-040, CT-041, CT-030, CT-080, CT-081 |
| Sprint 4 | Advanced announcements, documents | CT-031, CT-032, CT-033, CT-050, CT-104 |
| Sprint 5 | Documents, calendar | CT-051, CT-052, CT-060, CT-061, CT-082 |
| Sprint 6 | Reminders, interaction | CT-062, CT-063, CT-064, CT-065, CT-070, CT-071 |
| Sprint 7 | Search, administration, polish | CT-090, CT-091, CT-100, CT-103, the P1 tickets |
| Sprint 8 | Testing, web launch | CT-106, CT-107, CT-109, CT-124, CT-125–CT-128 |
| Sprint 9 | Desktop app (priority 2) | CT-014, CT-015 and the desktop part of features already on the web |

## Phase 2

See [backlog-phase2.md](backlog-phase2.md).
