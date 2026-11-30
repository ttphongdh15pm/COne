# COne operations runbook

For the people who run the server. Detailed design: `docs/TECH_SPEC.md`.

## 1. File storage (SeaweedFS)

- Container `objectstore`, data in the named volume `seaweed_data`. Do not delete this volume without a backup.
- The S3 access keys are in `deploy/secrets/seaweedfs_s3.json` (created by `scripts/init-secrets.sh`). Never commit this file.
- The Api creates the buckets `cone-uploads`, `cone-previews`, `cone-quarantine` on startup. If the Api log warns
  "File storage is not ready yet", check `docker compose ps objectstore` and that container's log.
- Browsers upload and download files through `https://<site>/cone-uploads/...` (forwarded by Caddy). If you change `CONE_SITE_URL`,
  restart the Api so URLs are signed for the new address.
- Switching to another S3 store (Garage, internal S3): set `Storage__ServiceUrl`, the access keys, the bucket names and the matching route in the Caddyfile. No code changes.

### Encryption at rest

COne does not encrypt files in the store itself. Data is protected by **disk encryption on the server**:

| Server | How |
| --- | --- |
| Linux (Podman/Docker) | Put the container engine's data directory (`/var/lib/containers` or `/var/lib/docker`, or the directory holding the volumes) on a **LUKS** partition (`cryptsetup luksFormat`, unlocked at boot through `/etc/crypttab`) |
| Windows (Docker Desktop / Podman Desktop) | Turn on **BitLocker** for the drive holding the WSL2 data (the system drive by default, file `ext4.vhdx`) |
| macOS (Docker Desktop) | Turn on **FileVault** |

Check after installing: `lsblk -f` (Linux, shows `crypto_LUKS`), `manage-bde -status` (Windows), `fdesetup status` (macOS).
Write down who holds the recovery key. The same applies to the PostgreSQL volume (`pg_data`) and to backups.

### Backups

Following the backup table in the TECH_SPEC (TS-15): copy the `seaweed_data` volume to a second drive or server every day, keep 30 days.

## 2. Background jobs (Hangfire)

- Container `worker` runs the jobs; several instances can run (`docker compose up -d --scale worker=2`), and each job is handled by only one.
- Dashboard: `https://<site>/ops/jobs`, signed in with an account that has the realm role `cone-admin`. It shows waiting, running, finished and failed jobs, and lets you retry failed ones.
- A job that fails after 3 attempts (1, 5, 15 minutes) becomes Failed and is logged at Error level with EventId 6001. Set up monitoring alerts on this log.
- **Installations from before CT-006:** Keycloak reads `cone-realm.json` only when the realm is first created. Go to Keycloak Admin → realm `cone` → Clients → `cone-web` → Valid redirect URIs and add `https://<site>/ops/signin-oidc`.

## 3. Link previews in comments (CT-042)

- The Api opens links in comments to read the page title (the `og:title` tag or `<title>`): at most 256 KB, 5 seconds, 3 redirects, ports 80/443 only. Results are cached in the Api's memory (6 hours when found, 30 minutes when not).
- **Public internet pages**: always fetched. The Api server needs direct internet access; an HTTP proxy is **not** used (a proxy hides the real address, so SSRF could not be checked). Without internet access, links still work, just without a title.
- **Internal addresses** (10.x, 172.16–31.x, 192.168.x, 100.64.x, IPv6 `fc00::/7`): only fetched when the host name is listed in `LINK_PREVIEW_INTERNAL_HOSTS` in `deploy/.env`, for example `*.tma.com.vn,wiki`. `*.tma.com.vn` matches `wiki.tma.com.vn` but not `tma.com.vn`.
- **Never** contacted: localhost/loopback, `169.254.x` (metadata), multicast, `0.0.0.0`, even when the host name is listed.
- At most 30 requests per user per minute (`429` above that). To turn it off completely: set `LinkPreview__Enabled=false` for the `api` service.

## 4. Notification email (CT-080)

- Set `SMTP_HOST` (and `SMTP_PORT`, `SMTP_SECURITY`, `SMTP_FROM`) in `deploy/.env` to the company SMTP relay. Empty `SMTP_HOST` = no email; notifications still appear in the app. In development, `compose.dev.yaml` sends everything to Mailpit: `http://localhost:8025`.
- If the relay needs a password, store it as a Docker/Podman secret and set `Email__PasswordFile` on the `worker` service (only the worker sends email). A missing file stops the service at start. Never put it in `.env`.
- Emailed by default: urgent and important posts, @mentions, invitations, read reminders. Normal posts stay in the app.
- Urgent email goes out at once. Everything else is sent as one digest per person every 15 minutes (recurring job `notification-email-digest`).
- A refused send is retried after 1, 5 and 15 minutes. After that the job is Failed in the dashboard (`/ops/jobs`), logged with EventId 6001, and the delivery stays `Failed` in `notification_deliveries` (column `last_error` holds the error type, never the content).
- Each email links to `https://<site>/notifications/email?type=<type>` to stop that type; the page asks before stopping. Urgent posts cannot be stopped (TS-11.4).

## 5. Several api replicas (CT-080)

- `docker compose up -d --scale api=2` (or `podman compose ...`). The `cache` service (Valkey) carries realtime messages between replicas; nothing else is needed (ADR-0007).
- **Existing installations:** run `scripts/init-secrets.sh` (or `.ps1`) once more; it creates the new `deploy/secrets/cache_password` and keeps the other secrets.
- One replica forwards Worker events (scheduled posts, post notifications). It logs "Listening for feed notifications from the worker"; the others wait. If it stops, another takes over within about 5 seconds.
- If `cache` is down, nobody gets live updates (with the backplane, even local clients receive through it) until it is back. Requests still work and nothing is lost: notifications stay in each person's list, and feeds show the change on reload.
- `web` replicas still need sticky sessions in the proxy (Blazor Server circuits); the `api` does not.

## 6. Virus scanning (CT-104)

- The `antivirus` service (ClamAV) scans every upload; it needs about 1.5 GB of RAM and loads its signatures for 1–2 minutes after a start. Until then scans wait and are retried (after 1, 5 and 15 minutes); files stay blocked meanwhile. If ClamAV is down for longer than about 20 minutes, the files uploaded in that time end up `Failed` and must be rescanned (see below).
- Signatures update themselves through freshclam in the same container, which needs outbound access to `database.clamav.net`. Without internet access, point freshclam at an internal mirror (`PrivateMirror` in a mounted `freshclam.conf`).
- `deploy/clamav/clamd.conf` is mounted over the image's config; keep its socket and user lines when you change it.
- A file whose scan fails 4 times stays blocked, and system admins get a notification. List them with `GET /api/admin/file-scans?status=Failed` and scan one again with `POST /api/admin/file-scans/rescan` (`{"storageKey": "..."}`), as a user with the `cone-admin` role.
- Infected files are moved to the `cone-quarantine` bucket and are never served. To inspect one, use the SeaweedFS S3 API with the admin credentials; delete it when done.
- System admins are recognised from their last sign-in: someone who just got the `cone-admin` role receives virus alerts after signing in once, and someone whose role was removed keeps receiving them until they sign in again.
- Password-protected archives and documents are blocked ("could not be checked"); a rescan blocks them again. The uploader must share such files unprotected.
