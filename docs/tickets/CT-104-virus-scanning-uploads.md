---
id: CT-104
title: "Virus scanning for uploaded files"
epic: EP-11
type: NFR
priority: P0
points: 5
status: in-progress
depends_on: [CT-005, CT-006]
urs: [NFR-01]
spec: [TS-9, TS-16]
sprint: 4
---

# CT-104 · Virus scanning for uploaded files

## Acceptance criteria

- [ ] Every uploaded file is scanned asynchronously by a ClamAV container whose virus signatures update themselves
- [ ] Infected files are quarantined; the uploader and admins are notified
- [ ] Files cannot be downloaded until their scan is finished

## Implementation notes

### Decisions (the user, 2026-11-30)

- Admins notified about an infected file: **system admins** (realm role `cone-admin`). The user record keeps an admin flag, refreshed at every sign-in, so the Worker can find them.
- A scan that cannot finish keeps the file **blocked** ("scan failed") until an admin rescans it (fail closed).
- Files uploaded before CT-104 are **scanned once** in the background and blocked until then.
- The plan below is approved.

### Plan

Files in scope today: community covers, post covers and post attachments (all go through `UploadService.CompleteAsync`). Documents (CT-050) will use the same path.

- **Domain:** `FileScan` (table `file_scans`, one row per storage key): community, uploader, status `Pending` / `Clean` / `Infected` / `Failed`, virus name, attempts, scanned at.
- **Application:** `IVirusScanner` port; `FileScanJob` (Worker): read the object, scan it, then `Clean`, or move it to `cone-quarantine`, delete it from `cone-uploads`, mark `Infected` and notify. `UploadService.CompleteAsync` writes the `Pending` row and queues the job. A recurring sweep requeues scans still pending after 5 minutes. `IFileStorage` gains `OpenReadAsync` and `MoveAsync`.
- **Infrastructure:** `ClamAvScanner` speaks clamd's `INSTREAM` protocol over TCP to `antivirus:3310` (no new package). `deploy/clamav/clamd.conf` raises `StreamMaxLength` from clamd's default 25 MB to above our 100 MB upload limit. Hangfire retries per TS-10.
- **Api:** no download URL until the file is `Clean`. `AttachmentResponse` gains `ScanStatus` and a null `Url` while pending or blocked; covers stay hidden until clean. Statuses are looked up in one query per response page.
- **Web:** attachments show "Checking for viruses…" or "Blocked: virus found" instead of a link (bUnit tests).
- **Notifications:** new types `file.infected` (uploader) and `file.infected.admin` (see question 1), through the CT-080 pipeline, with email.
- **Tests:** a real ClamAV container in `COne.Infrastructure.Tests` (EICAR test file detected, clean file passes, a 30 MB file passes the stream limit); job tests with fakes; integration tests: no URL before the scan, clean → URL, infected → quarantined, deleted from uploads, notified, never downloadable.
- **Risks:** the ClamAV container needs about 1.5 GB of RAM and loads signatures for a minute or two at start; CI gets slower by about two minutes. Changing the image's `clamd.conf` must keep its defaults (socket, user), so the test mounts the same file as compose.

## Open questions

_None. Answered 2026-11-30 (see Decisions)._
