---
id: CT-104
title: "Virus scanning for uploaded files"
epic: EP-11
type: NFR
priority: P0
points: 5
status: review
depends_on: [CT-005, CT-006]
urs: [NFR-01]
spec: [TS-9, TS-16]
sprint: 4
---

# CT-104 · Virus scanning for uploaded files

## Acceptance criteria

- [x] Every uploaded file is scanned asynchronously by a ClamAV container whose virus signatures update themselves (signature updates: checked by hand, see below)
- [x] Infected files are quarantined; the uploader and admins are notified
- [x] Files cannot be downloaded until their scan is finished

## Implementation notes

### Decisions (the user, 2026-11-30)

- Admins notified about an infected file: **system admins** (realm role `cone-admin`). The user record keeps an admin flag, refreshed at every sign-in, so the Worker can find them.
- A scan that cannot finish keeps the file **blocked** ("scan failed") until an admin rescans it (fail closed).
- Files uploaded before CT-104 are **scanned once** in the background and blocked until then.
- The plan below is approved.
- After the review (2026-11-30): password-protected (encrypted) files are **blocked** like failed scans; the admins' security alerts are **always emailed** (no unsubscribe), the uploader may stop theirs.

### Plan

Files in scope today: community covers, post covers and post attachments (all go through `UploadService.CompleteAsync`). Documents (CT-050) will use the same path.

- **Domain:** `FileScan` (table `file_scans`, one row per storage key): community, uploader, status `Pending` / `Clean` / `Infected` / `Failed`, virus name, attempts, scanned at.
- **Application:** `IVirusScanner` port; `FileScanJob` (Worker): read the object, scan it, then `Clean`, or move it to `cone-quarantine`, delete it from `cone-uploads`, mark `Infected` and notify. `UploadService.CompleteAsync` writes the `Pending` row and queues the job. A recurring sweep (every 5 minutes) requeues scans that were queued more than 30 minutes ago and never ran; files from before CT-104 get a scan once when the Worker starts. `IFileStorage` gains `OpenReadAsync` and `MoveAsync`.
- **Infrastructure:** `ClamAvScanner` speaks clamd's `INSTREAM` protocol over TCP to `antivirus:3310` (no new package). `deploy/clamav/clamd.conf` raises `StreamMaxLength` from clamd's default 25 MB to above our 100 MB upload limit. Hangfire retries per TS-10.
- **Api:** no download URL until the file is `Clean`. `AttachmentResponse` gains `ScanStatus` and a null `Url` while pending or blocked; covers stay hidden until clean. Statuses are looked up in one query per response page.
- **Web:** attachments show "Checking for viruses…" or "Blocked: virus found" instead of a link (bUnit tests).
- **Notifications:** new types `file.infected` (uploader) and `file.infected.admin` (see question 1), through the CT-080 pipeline, with email.
- **Tests:** a real ClamAV container in `COne.Infrastructure.Tests` (EICAR test file detected, clean file passes, a 30 MB file passes the stream limit); job tests with fakes; integration tests: no URL before the scan, clean → URL, infected → quarantined, deleted from uploads, notified, never downloadable.
- **Risks:** the ClamAV container needs about 1.5 GB of RAM and loads signatures for a minute or two at start; CI gets slower by about two minutes. Changing the image's `clamd.conf` must keep its defaults (socket, user), so the test mounts the same file as compose.

### Done (2026-11-30)

- Domain: `FileScan` (`file_scans`), `User.IsSystemAdmin`. Application: `Files/FileScanning.cs` (`IVirusScanner`, `IFileScanRepository`, `FileScanJob`, `FileScanService`, `FileScanStatuses`), `UploadService` seals finished uploads under a new key, `IFileStorage.OpenReadAsync` / `CopyAsync` / `MoveAsync`, `UserProvisioning` keeps the admin flag in step. Notification types `file.infected`, `file.infected.admin`, `file.scan.failed` with texts and email policy.
- Infrastructure: `Antivirus/ClamAvScanner` (INSTREAM over TCP, own timeout as an error, refused streams keep clamd's reason), `HangfireFileScanScheduler`, `FileScanRepository` (claims, sweep, backfill), `S3FileStorage` read/copy/move; migrations `AddFileScans` and `AddFileScanClaims`.
- Api: `UploadEndpoints` registers the scan; `PostFiles`, `CoverImages`, `CommunityEndpoints` give no URL before a clean scan and report `ScanStatus` / `CoverScanStatus`; `FileScanEndpoints` (admin list and rescan). Worker: sweep every 5 minutes, backfill at start.
- Web: `FileScanBadge` on attachments and covers; covers waiting for their scan can still be removed.
- Deploy: `deploy/clamav/clamd.conf` (110 MB stream limit, `AlertExceedsMax`, `AlertEncrypted`), worker storage access; TS-9, runbook section 6.
- Tests: domain `FileScanTests`; `FileScanJobTests` (clean, infected, retries, attempt limit, timeout, incomplete, move failure, already quarantined, claim held, sweep, backfill, statuses, rescan); `UploadServiceTests` (sealed key); `ClamAvScannerTests` with a real ClamAV container and the stack's `clamd.conf` (EICAR found, clean file, 100 MB accepted, 115 MB refused); `FileScanTests` integration (no URL until clean, a second PUT after the scan changes nothing served, quarantine and alerts, cover hidden until clean, failed scan blocked until an admin rescans, older files backfilled); bUnit `FileScanBadgeTests`, cover and attachment states.
- Review (code-reviewer): all Blocker/Major findings fixed. Not changed: `PostRepository` reads statuses with its own query (same rule as `FileScanRepository`); the `antivirus` container stays on `edge` for freshclam (limiting its outbound access is a follow-up).
- Follow-up (not in the criteria): an admin screen for blocked files and rescans; today it is the Api only (`/api/admin/file-scans`).
- By hand with `compose up`: freshclam updates signatures (`docker compose logs antivirus` shows "Database updated" or "up-to-date"); upload a file and see "Checking for viruses…" turn into a link; upload the EICAR test file and see it blocked, with an alert for the admins.

## Open questions

_None. Answered 2026-11-30 (see Decisions)._
