---
id: CT-050
title: "Upload, preview and download documents"
epic: EP-05
type: Story
priority: P0
points: 8
status: todo
depends_on: [CT-005, CT-104]
urs: [FR-30]
spec: [TS-9]
sprint: 4
---

# CT-050 · Upload, preview and download documents

## Acceptance criteria

- [ ] Drag and drop several files from Explorer/Finder, showing progress per file, cancellable midway
- [ ] Preview PDF, images, Word/Excel/PowerPoint right in the app
- [ ] Download the original file
- [ ] A file whose virus scan is not finished is "Being checked" and cannot be downloaded yet
- [ ] A "Save" button on documents (CT-072; `BookmarkTarget.Document`, listed on the Saved page)
- [ ] Dangerous extensions (`.exe`, `.bat`, `.js`...) are blocked from a configurable list

## Technical notes

Office files are converted to PDF for preview by the Gotenberg container (LibreOffice); see TS-9.

## Implementation notes

_Claude writes the plan, decisions, changed files and PR link here._

- 2026-11-30 (from CT-104): uploads are scanned through `file_scans` and `FileScanService`. `Document.ScanStatus` from the initial schema should follow it (or be dropped); never build a download URL unless `FileScanStatuses.IsDownloadable` says so.

## Open questions

_None._
