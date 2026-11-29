---
id: CT-005
title: "File storage service"
epic: EP-00
type: Tech
priority: P0
points: 5
status: done
depends_on: [CT-003]
urs: [FR-30, NFR-01]
spec: [TS-9]
sprint: 1
---

# CT-005 · File storage service

## Acceptance criteria

- [x] S3 file store (SeaweedFS) runs in a container, data on a named volume
- [x] The code only uses the S3 API; switching stores (Garage, another internal S3) needs no code change
- [x] Direct upload to the store through pre-signed URLs
- [x] Multipart upload for large files
- [x] Encryption at rest at the server's disk level, documented in the runbook
- [x] Files can only be downloaded through time-limited URLs issued after a permission check
- [x] Configurable file size limit (default to be settled in CT-101; 100 MB for now)

## Implementation notes

**Design (2026-11-29)**

- Port `IFileStorage` (Application) implemented by `S3FileStorage` (Infrastructure) with `AWSSDK.S3` 4.1.2 used only as an S3 protocol client, path-style, with the new SDK's default checksums turned off to suit S3-compatible stores. No AWS service is called.
- Two addresses: `Storage:ServiceUrl` (the Api calls the store inside the container network) and `Storage:PublicUrl` (= `CONE_SITE_URL`, for signing URLs for browsers). Caddy forwards `/cone-uploads/*`, `/cone-previews/*` to SeaweedFS keeping the Host, so signatures match, same origin (no CORS, `ETag` readable). `cone-quarantine` is never exposed.
- S3 keys are read from the `seaweedfs_s3_config` secret (`Storage:CredentialsFile`). The Api creates the buckets on startup, retrying while the store is not ready.
- `UploadService`: checks name, size, blocked extensions and file type per purpose; ≤ 50 MB gets one PUT URL, larger files use multipart (16 MB parts); "finished" reads the size/type back from the store and deletes files over the limit. The key `{purpose}/{community}/{user}/{id}{.ext}` lets the owner be checked without storing state.
- Shared route helper `MapUploadRoutes(purpose, permission, completed)`; the first feature using it is the community cover image (CT-020).
- Limits configured with `Storage:Limits:*` (for now: at most 100 MB/file, upload URLs 15 minutes, download URLs 5 minutes); official values settled in CT-101.
- Web: the `wwwroot/js/cone-upload.js` module uploads straight from the browser (single or multipart).

**Main files**: `src/COne.Application/Files/*`, `src/COne.Infrastructure/Storage/*`, `src/COne.Api/Endpoints/UploadEndpoints.cs`, `src/COne.Api/Storage/*`,
`src/COne.Contracts/Files/UploadContracts.cs`, `src/COne.Web/wwwroot/js/cone-upload.js`, `deploy/compose.yaml`, `deploy/Caddyfile`, `docs/runbook.md`, TS-9.

**Checks**: CI green at run 46205814531 (including 8 `S3FileStorageTests` and 5 `CommunityCoverTests` against a real SeaweedFS). Encryption at rest is server configuration, documented in `docs/runbook.md`; routing through Caddy needs a manual check with `compose up`.

**Tests**: `UploadServiceTests`; `S3FileStorageTests` (Integration, real SeaweedFS: upload/download with pre-signed URLs, wrong Content-Type rejected, expired and unsigned URLs rejected, multipart, aborting multipart, deletion); `CommunityCoverTests` (Integration, through the Api).

## Open questions

- Official values for the maximum size and blocked extensions: settled in CT-101.
- Virus scanning (ClamAV) and previews (Gotenberg) after upload run as background jobs: done with CT-006 and the documents tickets.
