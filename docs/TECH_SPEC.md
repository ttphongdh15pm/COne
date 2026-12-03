# Technical specification – COne

- **Version:** 1.3 (draft)
- **Date:** 2026-11-28
- **Related documents:** `URS.md` (business requirements), `tickets/` (delivery plan, one file per ticket)
- **Section codes:** every section has a `TS-<number>` code for tickets to cite

---

## TS-1. Scope and principles

This document describes how the requirements in `URS.md` are implemented: architecture, components, deployment, security and operations.

**Mandatory principles**

1. **No cloud services.** Every component is self-hosted in containers.
2. **Container runtime:** Docker Desktop or Podman / Podman Desktop. One set of compose files runs on both.
3. **Data stays on the organization's infrastructure:** database, files, logs, backups.
4. **No vendor lock-in:** only open-source software or standard protocols (S3, OIDC, SMTP, iCalendar).
5. **Source code and CI live on GitHub** (GitHub Actions). This only holds the code and runs builds; the application and its data do not run in the cloud.

**Clients:** (1) a **web** app in Blazor + Radzen, built first; (2) a C# **desktop app** (Avalonia UI), Windows first, built later (ADR-0005). Mobile comes in a later phase, so the MVP needs no Google/Apple push services.

---

## TS-2. Overall architecture

```mermaid
flowchart LR
    B[Browser] -->|HTTPS + SignalR| RP[Reverse proxy<br/>Caddy]
    U[Desktop app<br/>Avalonia] -->|HTTPS + SignalR| RP
    RP --> WEB[Web app<br/>Blazor + Radzen]
    WEB -->|HTTP + token| API
    RP --> API[Backend API<br/>ASP.NET Core]
    RP --> UPD[App update feed<br/>static files]
    RP --> KC[Keycloak]
    API --> PG[(PostgreSQL)]
    API --> S3[(SeaweedFS<br/>S3 API)]
    API --> SE[(Meilisearch)]
    PG --> WK[Worker<br/>Hangfire: jobs + schedules]
    WK --> PG
    WK --> SMTP[Internal SMTP]
    WK --> AV[ClamAV]
    WK --> GB[Gotenberg]
    KC --> LDAP[(Internal AD / LDAP)]
```

| Layer | Component | Role |
| --- | --- | --- |
| Edge | Reverse proxy | TLS, routing, compression, request size limits |
| Clients | Web (Blazor + Radzen), desktop app (Avalonia) | User interface; both only call the Api and receive realtime updates over SignalR |
| Application | Backend API (ASP.NET Core, .NET 10) | REST API, SignalR hub |
| Background processing | Worker | Scheduled jobs, sending notifications, virus scanning, previews, index updates |
| Data | PostgreSQL, SeaweedFS, Meilisearch | Storage (also the Hangfire job queue), files, search |
| Identity | Keycloak | SSO over OIDC, federation with internal AD/LDAP |

**Design principles**

- The API is **stateless**: several replicas can run behind the reverse proxy
- Every heavy or bulk task goes through the queue, never inside a request
- The worker is **idempotent**: running a job again creates no duplicate result

---

## TS-3. Container catalogue

| Service | Image (suggested) | Internal port | Volume | Notes |
| --- | --- | --- | --- | --- |
| `proxy` | `caddy:2` | 80, 443 (public) | `caddy_data`, `caddy_config` | The only service with public ports |
| `web` | built from `src/COne.Web/Dockerfile` | 8080 | – | Blazor Interactive Server; several instances need sticky sessions |
| `api` | built from `src/COne.Api/Dockerfile` | 8080 | – | Stateless, scales horizontally |
| `worker` | built from `src/COne.Worker/Dockerfile` | – | – | Hangfire server: scheduled jobs, sending notifications |
| `db` | `postgres:17` | 5432 | `pg_data` | Application data + Hangfire job store |
| `objectstore` | `chrislusf/seaweedfs` | 8333 (S3) | `seaweed_data` | S3-compatible API. Not MinIO: the community edition stopped publishing images in 10/2025 and its repository was archived in 2/2026 |
| `cache` | `valkey/valkey:8.1-alpine` | 6379 | – | SignalR backplane so several `api` replicas reach every client (ADR-0007); no persistence |
| `search` | `getmeili/meilisearch` | 7700 | `search_data` | Switch to OpenSearch at large scale |
| `auth` | `quay.io/keycloak/keycloak` | 8080 | uses `db` (separate schema) | |
| `antivirus` | `clamav/clamav` | 3310 | `clamav_db` | Updates virus signatures itself |
| `preview` | `gotenberg/gotenberg` | 3000 | – | Converts Office files to PDF |
| `mail` (Dev only) | `axllent/mailpit` | 1025, 8025 | – | Catches email during development |
| `prometheus`, `grafana`, `loki` | official images | 9090, 3000, 3100 | `*_data` | Monitoring, see TS-14 |
| `backup` | `postgres:17` + cron script | – | `backup_data` | See TS-15 |

**Realtime feed (CT-030):** hub `/hubs/feed` on the Api (`FeedHub`). Clients call `JoinCommunity(communityId)` (checked with `ReadPosts`, like REST) and then receive `PostEvent` (`Published`/`Updated`/`Deleted`/`Comments`, ids only, no content; clients fetch the post again through the Api). Drafts raise no events.
The web runs Blazor Server, so the **web server** opens the SignalR connection to the Api with the user's access token (one connection per session, reconnecting and rejoining groups by itself) and updates the page over the circuit it already has; the browser never calls the Api directly. The desktop will connect to the hub directly.
Background jobs (Worker) report changes through PostgreSQL `NOTIFY cone_feed` (CT-031); the Api `LISTEN`s on this channel and forwards events to the hub, so no extra service is needed. These notifications are best effort: a lost event only means the reader has to reload.

**Image rules**

- Pin versions (fixed tag or digest), **never `latest`**
- Self-built images: run as a non-root user, with a `HEALTHCHECK`
- Keep images in an internal registry (Harbor / registry:2) or a private GitHub Container Registry

---

## TS-4. Deployment with Docker Desktop / Podman

### TS-4.1 File layout

```
deploy/
├── compose.yaml            # services shared by every environment
├── compose.dev.yaml        # Mailpit, debug ports, source mounts
├── compose.prod.yaml       # resource limits, restart policy, replica counts
├── .env.example            # sample environment variables, no real secrets
├── secrets/                # real secrets, NEVER committed (in .gitignore)
└── Caddyfile
```

Run:

```bash
# Docker
docker compose -f compose.yaml -f compose.prod.yaml up -d
# Podman
podman compose -f compose.yaml -f compose.prod.yaml up -d
```

### TS-4.2 Compose file

The real file is `deploy/compose.yaml` in the repository; when this document and the file differ, **the file in the repository wins**. Rules:

- Only `proxy` has `ports`; every other service sits only on the `backend` network (`internal: true`)
- Secrets are declared under `secrets:` and read from `/run/secrets/<name>`; no passwords in environment variables
- Every service has a `healthcheck`; dependent services use `depends_on: { condition: service_healthy }`
- Images use the full name (`docker.io/library/postgres:17`) and a fixed tag
- Data lives on named volumes

### TS-4.3 Docker and Podman compatibility

| Issue | Solution |
| --- | --- |
| Rootless Podman cannot open ports < 1024 | Map `8080:80`, `8443:443`, or set `net.ipv4.ip_unprivileged_port_start=80` on the server |
| SELinux blocks bind mounts (Fedora, RHEL) | Add the `:Z` or `:z` suffix to bind-mounted volumes |
| `depends_on.condition` | Needs `podman compose` with the `docker-compose` v2 provider, or `podman-compose` ≥ 1.1; test both |
| Short image names | Always write the full registry, for example `docker.io/library/postgres:16.4` |
| Start on server boot (Podman) | Generate Quadlet / systemd units from compose, or `restart: unless-stopped` with `podman-restart.service` |
| Volume performance on macOS/Windows | Use named volumes instead of bind mounts for data |

### TS-4.4 Environments

| Environment | Where | Notes |
| --- | --- | --- |
| Dev | Developer machine, Docker Desktop or Podman Desktop | `compose.dev.yaml`, sample data |
| Staging | Internal Linux server, Docker Engine or Podman | Same configuration as Production, fake data |
| Production | Internal Linux server, Docker Engine or Podman | `compose.prod.yaml`, backups on |

**Note:** Docker Desktop and Podman Desktop are workstation tools. Production should run Docker Engine or Podman on Linux with the same compose files. Docker Desktop needs a paid licence for organizations with more than 250 employees or more than USD 10 million in annual revenue; Podman is free.

### TS-4.5 Release process

1. CI builds images, tagged with the version (`1.4.0`) and the commit SHA
2. Image vulnerability scan (Trivy); stop on any Critical finding
3. Push the images to the internal registry
4. On the server: update the tag in `.env`, run `compose pull` then `compose up -d`
5. Database migrations run automatically in a separate job before `api` starts
6. Rollback: set the tag back to the previous version and run `compose up -d` again; migrations must stay backward compatible for at least 1 version

---

## TS-5. Network, reverse proxy, TLS

- Only `proxy` opens public ports; the `backend` network is declared `internal: true`
- Routing: `/api` and `/hubs` (SignalR) → `api`, `/auth` → `auth`, `/updates` → desktop app update feed, every other path → `web`
- TLS: certificates from the organization's internal CA; without one, Caddy generates them itself (`tls internal`) and the root CA is distributed to users' machines
- Force HTTPS, enable HSTS, TLS 1.2 or later only
- Body size limited to the maximum file size (TS-9)
- Users outside the internal network: VPN, or the proxy opened to the internet through the organization's firewall (to be decided)

---

## TS-6. Authentication and authorization

### TS-6.1 Sign-in

- **Keycloak** is the identity provider; the applications connect over **OpenID Connect**
- Keycloak federates (User Federation) with the **internal AD/LDAP**; without AD, Keycloak's own accounts are used
- Web: Authorization Code + PKCE on the `COne.Web` server (BFF model), `HttpOnly` session cookie, tokens never reach the browser (CT-017)
- Desktop app: Authorization Code + PKCE, opening the system browser and receiving the result on a loopback redirect (`http://127.0.0.1:<port>`), library `Duende.IdentityModel.OidcClient`
- Access tokens ≤ 1 hour, refresh tokens ≤ 8 hours (configurable)
- Refresh tokens stored encrypted: DPAPI on Windows, Keychain on macOS, libsecret on Linux
- MFA (phase 2): turn on Keycloak's built-in OTP

**Configured (CT-010)**
- Realm `cone` is imported from `deploy/keycloak/import/cone-realm.json` on first start. Clients: `cone-web` (confidential, PKCE), `cone-desktop` (public, PKCE, loopback redirect), `cone-api` (audience only).
- Access tokens 15 minutes, sessions expire after 8 hours idle, refresh tokens are single-use. Self-registration off.
- The Api validates JWTs with `Microsoft.AspNetCore.Authentication.JwtBearer`. Inside the container network the signing keys come from `http://auth:8080`, while the issuer is the public address `CONE_SITE_URL`.
- **Every endpoint requires sign-in by default** (fallback policy). Only health, meta and OpenAPI (Dev environment) allow anonymous access.
- **Allowed email domains** are configured with `Authentication:AllowedEmailDomains` (default `tma.com.vn`) and checked on every `GET /api/me`. Exact, case-insensitive match: `tma.com.vn` does not allow `mail.tma.com.vn`. Add domains with the environment variable `Authentication__AllowedEmailDomains__1=...`.
- `GET /api/me`: on first sign-in, creates the user from the `sub`, `email`, `name` claims.
- **Separate accounts in Keycloak, no AD/LDAP connection** (decided by the user on 2026-11-28). **Administrators create accounts**, self-registration off (decided by the user on 2026-11-28).
- Passwords: at least 12 characters, not equal to the user name or email, none of the last 3 passwords reused. Temporary lockout after 10 failed attempts.
- Forgotten password: email through the internal SMTP (configured in the realm's Email settings).
- AD can still be used later: turn on User federation in Keycloak, no code changes.

**Web sign-in (CT-017, BFF model)**
- `COne.Web` uses OpenID Connect (code + PKCE, client `cone-web` with a secret). The browser only holds the `cone.auth` cookie (`HttpOnly`, `SameSite=Lax`, expires after 8 hours idle).
- Access, refresh and id tokens live in `TokenStore` (server memory), keyed by a random session key stored in the cookie. When the web restarts, users sign in again; several `web` instances use sticky sessions.
- Right after Keycloak authenticates, the web calls `GET /api/me`: the Api creates the user on first sign-in and checks the email domain. A domain that is not allowed redirects to `/account/denied`. If the browser has no language cookie yet, `users.locale` is used.
- `IConeApiClient` attaches the access token to every Api call and refreshes it 60 seconds before it expires. Refresh tokens are single-use, so refreshing is serialized.
- Sign-out: `POST /account/logout` (with antiforgery) deletes the cookie and tokens and ends the Keycloak session (sending `id_token_hint`).
- Every page requires sign-in by default; anonymous access only for `/account/login`, `/account/denied`, `/culture/set`, `/health/live` and static files.
- Behind Caddy: set `ASPNETCORE_FORWARDEDHEADERS_ENABLED` so redirect URIs use `https`.

### TS-6.2 Authorization

- System roles (Admin) live in Keycloak; community roles live in the application database
- Every API checks permissions through one shared policy layer: `can(user, action, resource)`
- Permission matrix: section TS-6.3 (approved on 2026-11-28)

**User administration (CT-013, FR-03)**
- `/admin/users` (web) and `/api/admin/users` (Api), for system admins only. The list is every Keycloak account, read through the **Keycloak Admin REST API**; accounts that never signed in to COne show as such.
- The Api calls Keycloak with the confidential client `cone-api-admin` (client credentials; service account with `realm-management` `view-users`, `query-users`, `manage-users`, `view-realm`), secret `CONE_API_ADMIN_CLIENT_SECRET`, configuration section `IdentityAdmin` (`BaseUrl`, `ClientSecret`). Plain HTTP, no SDK (ADR-0001). Not configured or not reachable: 503.
- Service accounts (usernames `service-account-*`, such as `cone-api-admin`'s own) are never listed or changed. Search sends `*term*` (Keycloak matches word starts otherwise); with search and status together the total comes from a one-row probe, because Keycloak's count ignores `enabled` when `search` is set.
- **Lock (fails closed):** set `users.is_active = false` first, then disable the Keycloak account and end its sessions (`POST /users/{id}/logout`). Unlock: enable in Keycloak first, then `is_active = true`. Both sides are written every time, so repeating repairs a half-done change; the list shows "Locked" when either side says so and "Partly locked" when they disagree. The Api resolves the current user on every request, so a locked user's still-valid token gets **401** with problem type `https://cone/errors/account-locked` from the next call; the web then sends them to sign in, where Keycloak refuses the account. `GET /api/me` answers 403 with the same type and the web shows "Your account is locked". An admin cannot lock their own account (the user's decision 2026-12-01). Notifications are not pushed to a locked user's open tabs, and the jobs dashboard cookie is rejected on the next request when its user is locked or no longer an admin.
- **Admin role:** `cone-admin` is granted or revoked in Keycloak; permission checks read it from the token, so it applies at the user's next token refresh (at most 15 minutes) or sign-in. `GET /api/me` returns `IsSystemAdmin`; the web stores it as the `cone:admin` claim at sign-in, only to show the link in the user menu.

### TS-6.3 Permission matrix (approved on 2026-11-28)

**Implementation (CT-011):**
- Permission table: `COne.Domain.Communities.PermissionMatrix`, list of actions: `CommunityPermission`. The `PermissionMatrixTests` test records the table below independently of the code: when permissions change, change this table, the code and the test.
- Checking: `CommunityAuthorizer` (Application). Community endpoints add `.RequireCommunityPermission(CommunityPermission.X)`; the filter reads `{communityId}` and `{channelId}` from the route and returns 404 or 403 following the rules at the end of this section.
- System admins: realm role `cone-admin` in Keycloak (claim `realm_access.roles`).
- "Own" rules (editing or deleting content the user created) and "who may be removed" (`PermissionMatrix.CanRemoveMember`) are checked by each use case.

Legend: ✓ allowed · – not allowed · "own" means only for content the person created. **Admin** (system role in Keycloak) may do everything in every community.

| Action | Owner | Moderator | Member | Guest | Not a member |
| --- | --- | --- | --- | --- | --- |
| **Community** | | | | | |
| View a public community | ✓ | ✓ | ✓ | ✓ | ✓ (view and join) |
| View a private / invite-only community | ✓ | ✓ | ✓ | ✓ | Private: name only, can ask to join. Invite-only: not visible |
| Edit details, visibility, archive the community | ✓ | – | – | – | – |
| Create, edit, reorder, archive channels | ✓ | ✓ | – | – | – |
| Turn "Members may post" on/off for a channel | ✓ | ✓ | – | – | – |
| Invite, approve join requests | ✓ | ✓ | – | – | – |
| Remove members | ✓ | ✓ (Members and Guests only) | – | – | – |
| Change member roles | ✓ | – | – | – | – |
| Leave the community | ✓ (except the last Owner) | ✓ | ✓ | ✓ | – |
| **Announcements** | | | | | |
| Read, confirm reading | ✓ | ✓ | ✓ | ✓ | – |
| Post | ✓ | ✓ | When the channel allows | – | – |
| Mark Important | ✓ | ✓ | When the channel allows | – | – |
| Mark Urgent, pin, schedule | ✓ | ✓ | – | – | – |
| Edit, delete posts | ✓ | ✓ | Own | – | – |
| View read statistics | ✓ | ✓ | Own posts | – | – |
| **Interaction** | | | | | |
| Comment, react | ✓ | ✓ | ✓ | – | – |
| Delete comments | ✓ | ✓ | Own | – | – |
| Report abuse | ✓ | ✓ | ✓ | ✓ | – |
| Handle abuse reports | ✓ | ✓ | – | – | – |
| **Documents** | | | | | |
| View, download documents | ✓ | ✓ | ✓ | ✓ (except restricted folders) | – |
| Upload documents | ✓ | ✓ | ✓ | – | – |
| Create, rename, delete folders; restrict folder access | ✓ | ✓ | – | – | – |
| Delete documents | ✓ | ✓ | Own | – | – |
| Create share links | ✓ | ✓ | – | – | – |
| **Calendar** | | | | | |
| View events, RSVP | ✓ | ✓ | ✓ | ✓ | – |
| Create, edit, cancel events | ✓ | ✓ | – | – | – |
| **System administration** | | | | | |
| View the audit log, system settings, manage users | Admin only | | | | |

General rules:
- An expired Guest (`expires_at`) counts as not a member.
- Without permission the Api returns 403. Not found, or a community the user may not see, returns 404 (without revealing that the community exists).

### TS-6.4 Moderation (CT-100, FR-80)

- Members report a post or comment (`ReportContent`) with a reason (Spam, Harassment, Inappropriate, Misinformation, Other + note) into `content_reports`. One open report per person and item; nobody reports their own content.
- Moderators and owners (`HandleReports`) see one queue entry per reported item, with reasons and notes but **not who reported**. Their decision (keep, hide or delete, optionally with a warning of at most 200 characters) closes every open report of the item.
- **Hidden** (`posts.hidden_at`, `comments.hidden_at`): left out of feeds, post pages, the unread count, email, new-post notifications and comment lists, except for the author and `HandleReports`; a hidden comment looks deleted to others (a placeholder without reactions while it has replies). Every endpoint that names a hidden post or comment (comments, reactions, read confirmation, bookmarks) answers 404 to others (`HiddenContentAccess`). No @mention or read reminder goes out of hidden content. Saved leaves hidden posts out for everyone but the author. Moderators show it again with `DELETE .../hidden`.
- Nobody moderates their own content: it is left out of their queue and count, and resolve, hide and show again give 403 (the user's decision).
- Resolving runs in one transaction that locks the item's open reports (`FOR UPDATE`): of two concurrent decisions one applies, the other gets 404.
- Reporters get `report.resolved.action` or `report.resolved.kept` (in-app), never which action; a warned author gets `moderation.warning` (in-app and email, no unsubscribe) with the moderator's message.

---

## TS-7. Data

### TS-7.1 Main entities

| Group | Tables |
| --- | --- |
| Users | `users`, `user_settings`, `devices` |
| Community | `communities`, `channels`, `memberships`, `join_requests` |
| Content | `posts`, `post_reads`, `post_attachments`, `comments`, `reactions`, `bookmarks` |
| Documents | `folders`, `documents`, `document_permissions`, `share_links` |
| Calendar | `events`, `event_exceptions`, `event_audiences`, `reminders`, `rsvps` |
| Notifications | `notifications`, `notification_deliveries`, `notification_preferences` |
| Administration | `reports`, `audit_logs`, `system_settings` |

### TS-7.1b Entity relationship diagram (ERD, MVP)

```mermaid
erDiagram
    users ||--o{ memberships : "joins"
    communities ||--o{ memberships : "has"
    communities ||--o{ channels : "is split into"
    channels ||--o{ posts : "contains"
    users ||--o{ posts : "writes"
    posts ||--o{ post_reads : "is read"
    posts ||--o{ attachments : "attaches"
    posts ||--o{ comments : "has"
    comments ||--o{ comments : "replies to"
    communities ||--o{ folders : "has"
    folders ||--o{ folders : "subfolders"
    folders ||--o{ documents : "contains"
    communities ||--o{ events : "holds"
    events ||--o{ event_exceptions : "exceptions"
    events ||--o{ reminders : "reminds"
    events ||--o{ rsvps : "responses"
    users ||--o{ rsvps : "answers"
    users ||--o{ notifications : "receives"
```

- `reactions` attach to a post or comment through `target_type` + `target_id` (no foreign key).
- `audit_logs` has no foreign keys, so records survive when the object is deleted.
- Secondary tables not in the core MVP (`bookmarks`, `join_requests`, `share_links`, `document_permissions`, `event_audiences`, `notification_deliveries`, `notification_preferences`, `reports`, `system_settings`, `user_settings`, `devices`): feature tickets create them when needed.

### TS-7.2 Rules

- UUID v7 primary keys (sortable by time)
- Every time column is `timestamptz`, stored in **UTC**
- Soft delete (`deleted_at`) for `posts`, `documents`, `events`, `comments`
- Full UTF-8 encoding to store emoji
- Migrations managed by a tool (Flyway / EF Migrations / Prisma...), kept in the repository
- `audit_logs` allows INSERT only (UPDATE/DELETE revoked at the database level)

---

## TS-8. Content, formatting, emoji

- **Decided (ADR-0006, 2026-11-29):** Word-style editing with `RadzenHtmlEditor`, stored as **sanitized HTML** against a whitelist; a plain-text version is derived from the HTML for search, previews and text email
- Web: the `RichTextEditor` component (wraps `RadzenHtmlEditor`, toolbox per `Full`/`Comment` profile) and `RichTextView` (shows sanitized HTML, same CSS as the editing area)
- Shortcuts Ctrl/Cmd + B, I, U (browser), Ctrl/Cmd + K (insert link); quick typing `# `, `## `, `### `, `- `, `1. `, `> `, ```` ``` ````, `**text**` (module `wwwroot/js/cone-editor.js`)
- Content pasted into the editor is sanitized by the Api right away (`POST /api/content/clean`), dropping foreign styles from Word/browsers
- Desktop app: the HTML display and editing library for Avalonia is chosen in a separate ADR (sprint 9)
- Library: HtmlSanitizer (sanitizing, based on AngleSharp)
- Server-side sanitizing against a whitelist of tags/attributes; blocks `script`, `iframe`, `on*`, `javascript:`
- Toolbox: bold, italic, underline, strikethrough, text colour, highlight, H1–H3, lists, tables, quotes, code, links
- Comments use a reduced toolbox: bold, italic, links, inline code
- Emoji are stored as **Unicode**; the desktop app bundles a colour emoji font (for example Noto Color Emoji) for a consistent look, never loaded from an external CDN
- Web (CT-041): the **Noto Color Emoji** font (OFL) is bundled in `wwwroot/fonts/noto-color-emoji/`, split by `unicode-range` so the browser only downloads the parts with emoji being shown; the font is last in `--rz-text-font-family`, so ordinary text keeps the theme font. Emoji data (English and Vietnamese names, groups, skin tones, shortcodes) comes from `emojibase-data` (MIT), generated by `scripts/emoji/build-emoji-assets.py` into `wwwroot/emoji/emoji-data.json`; it is only loaded when the picker opens or `:` is typed
- The picker and `:name:` suggestions run entirely in the browser (`cone-emoji.js`, pure logic in `cone-emoji-core.js` with `node --test` tests in CI). "Recently used" and the chosen skin tone live in the browser's `localStorage` (a per-machine convenience, not synced across machines)
- Comments (CT-042): the `Comment` profile turns `http(s)://...` or `www....` addresses typed as text into links (text in `<code>` and existing links are left alone). Under each comment the titles of up to 3 linked pages are shown through `POST /api/content/link-previews` (limited to 30 requests/minute/user). The Api fetches titles with SSRF protection: the address is checked after DNS resolution in `ConnectCallback` for every connection, redirects included; internal addresses only for host names in `LinkPreview:InternalHosts`; loopback, link-local and multicast are always blocked; no proxy is used (see `docs/runbook.md` section 3)
- Mentions (CT-070): comments may contain `<span class="mention" data-user-id="…">@Name</span>`; the server keeps only mentions of active members of the community and rewrites the name from the database; other spans and classes are removed
- Database: created with `--encoding=UTF8` (the postgres image's default, stated in compose); a test checks it
- Announcement level: enum `normal | important | urgent` on `posts`

---

## TS-9. File storage

**Upload flow**

```mermaid
sequenceDiagram
    participant C as Client
    participant A as API
    participant M as SeaweedFS (S3)
    participant W as Worker
    C->>A: Ask for an upload URL (name, size, type)
    A->>A: Check permission, extension, size
    A-->>C: Pre-signed URL (expires in 15 minutes)
    C->>M: Upload directly (multipart if > 50 MB)
    C->>A: Report the upload as finished
    A->>W: Enqueue a job
    W->>M: Read the file
    W->>W: Scan with ClamAV
    alt Clean
        W->>W: Preview through Gotenberg, update the index
        W->>A: Status = ready
    else Infected
        W->>M: Move to the quarantine bucket
        W->>A: Status = blocked, send an alert
    end
```

- Storage through the **S3 API** (the `AWSSDK.S3` library is used only as an S3 protocol client, never calling AWS); SeaweedFS by default, replaceable with Garage or another internal S3 store without code changes
- Buckets: `cone-uploads` (original files), `cone-previews`, `cone-quarantine` (names configurable, `Storage:*Bucket`). The Api creates the buckets on startup (retrying while the store is not ready)
- **Pre-signed URL path (CT-005):** the Api signs URLs for the public address `Storage:PublicUrl` (= `CONE_SITE_URL`), path-style `https://<site>/cone-uploads/<key>?X-Amz-...`.
  Caddy forwards `/cone-uploads/*` and `/cone-previews/*` to `objectstore:8333` keeping the Host, so the signature still matches. Same origin as the web, so browsers need no CORS and can read each part's `ETag` header. The `cone-quarantine` bucket is never exposed
- The Api talks to the store through `Storage:ServiceUrl` (`http://objectstore:8333`); access keys are read from the `seaweedfs_s3_config` secret (`Storage:CredentialsFile`), never from environment variables
- Key: `{purpose}/{communityId}/{userId}/{random id}{.extension}`. The Api checks the key when the upload is reported finished, without storing upload session state; the original file name is stored in the feature's table (documents, attachments)
- Single upload when the file is ≤ `Storage:Limits:MultipartThresholdBytes` (50 MB); larger files use multipart, `PartSizeBytes` (16 MB) per part. Upload URLs expire after 15 minutes
- A pre-signed PUT cannot limit the size, so the "upload finished" step reads the size and type back from the store; over the limit, the file is deleted and `413`/`415` returned
- Encryption at rest: server disk encryption (LUKS / BitLocker), see `docs/runbook.md`; consider application-level encryption for sensitive files
- Downloads through pre-signed URLs that expire after 5 minutes, issued after a permission check. Community cover images have a URL in every community response (whoever sees the community sees its cover)
- Maximum file size and blocked extensions: currently configured with `Storage:Limits:MaxFileSizeBytes` (100 MB for now) and `Storage:Limits:BlockedExtensions`; to move into `system_settings`, with values settled in CT-101. Cover images: at most 5 MB, PNG/JPEG/WebP/GIF

**Virus scanning (CT-104, NFR-01)**

- **Sealed key:** when an upload is reported finished, the Api copies the object to a new key and deletes the old one. The pre-signed upload URL (valid 15 minutes) only writes the old key, so nobody can replace a file after its clean scan.
- Every finished upload gets a row in `file_scans` (key, community, uploader, status `Pending` / `Clean` / `Infected` / `Failed`) and a Hangfire job `FileScanJob.ScanAsync`. The Worker streams the object from the store to clamd (`INSTREAM` over TCP, `antivirus:3310`); nothing touches the Worker's disk.
- **Downloads only after a clean scan (TS-16):** the Api builds no download URL for a file whose scan is not `Clean` (attachments carry `ScanStatus`; covers stay hidden). A key without a scan row counts as pending (fail closed).
- Infected: the object moves to `cone-quarantine` (never exposed) before the status is written; the uploader gets `file.infected`, every system admin `file.infected.admin` (high priority, emailed at once). System admins are found through `users.is_system_admin`, copied from the `cone-admin` realm role at every sign-in.
- A job first claims the scan (`claimed_until`, conditional update), so a second job for the same file does nothing. An attempt that cannot finish (scanner down or slower than 5 minutes, store or quarantine move failing) is retried by Hangfire (1, 5, 15 minutes); after 4 attempts the file stays `Failed` (blocked) and the admins get `file.scan.failed`.
- **Fail closed (the user's decision):** encrypted archives and documents, and archives above the scan limits, come back from clamd as `Heuristics.Encrypted.*` / `Heuristics.Limits.Exceeded.*` (`AlertEncrypted`, `AlertExceedsMax`) and are blocked as `Failed` at once, with the admins told.
- Email: the admins' alerts (`file.infected.admin`, `file.scan.failed`) cannot be unsubscribed; the uploader may stop `file.infected` emails (the user's decision). Admins list blocked files and rescan failed ones: `GET /api/admin/file-scans?status=Failed`, `POST /api/admin/file-scans/rescan`. An infected file is never released through the app.
- When the Worker starts it queues `BackfillAsync`, which gives a pending scan to every referenced file that has none (files uploaded before CT-104). The recurring job `file-scan-sweep` (every 5 minutes) requeues pending scans that no job holds, were queued more than 30 minutes ago and have no Hangfire retry still due, 500 at a time.
- `deploy/clamav/clamd.conf` keeps the image's settings and raises `StreamMaxLength` to 110 MB (clamd's default 25 MB is below the upload limit). Signatures update themselves (freshclam in the same container, volume `clamav_db`).

---

## TS-10. Queues and scheduled jobs

| Job type | Trigger | Notes |
| --- | --- | --- |
| Scheduled post | The scheduled time | Within 1 minute |
| Reminder | Each reminder point of each occurrence | Computed in UTC |
| Notification fan-out | New post/event | Batches of 500 people per job |
| Virus scan, preview | Upload finished | |
| Search index update | Content created/changed/deleted | |
| Clean-up | Daily | Expired share links, old device tokens |

- **Hangfire** with the PostgreSQL store: both queue and scheduler, no RabbitMQ needed for the MVP; the Hangfire dashboard is open to admins only, through the proxy
- Retries with backoff: 1, 5, 15 minutes; after 3 attempts the job becomes Failed and an alert is raised
- Idempotency key: `(notification_id, user_id, channel)`

**Implementation (CT-006)**

- Hangfire 1.8 + `Hangfire.PostgreSql`, schema `hangfire` in the `cone` database. The **Worker** runs the Hangfire server and creates/upgrades the schema on startup; the **Api** only enqueues jobs and hosts the dashboard. Several worker containers can run: jobs are fetched with row locks (`FOR UPDATE SKIP LOCKED`), so each job runs on one worker only
- Scheduled jobs: the server polls every 15 seconds (at most about 15 seconds late, within the 1-minute target). New jobs start within about 2 seconds (`QueuePollInterval`)
- Global retries: 3 attempts after 1, 5, 15 minutes, then Failed; a Failed job is logged at Error level (EventId 6001) for monitoring alerts (TS-14). Admins retry jobs from the dashboard
- Port `IBackgroundJobs` (Enqueue, Schedule, Cancel) in Application; job arguments are ids, not entities
- Idempotency: `IIdempotencyStore.RunOnceAsync(key, ...)` writes the key to the `job_idempotency_keys` table (primary key, `ON CONFLICT DO NOTHING`); failed work releases the key so the retry can carry on. The daily job `cleanup-idempotency-keys` deletes keys older than 30 days
- Dashboard: `/ops/jobs` on the Api, admins only (realm role `cone-admin`). Sign-in through Keycloak with the `cone-web` client (redirect `/ops/signin-oidc`) into a separate `cone.ops` cookie used only for `/ops`; a bearer token cannot open the dashboard
- Several workers in parallel never process the same job twice (Hangfire locks jobs through PostgreSQL)

---

## TS-11. Notifications

### TS-11.1 In the app

- **SignalR** hub in `api`; the desktop app keeps the connection and reconnects by itself
- Several `api` replicas: the Valkey (Redis-compatible) backplane, and one elected replica forwards Worker signals (ADR-0007)
- On a new notification the app shows an **operating system toast** (Windows App Notifications; macOS/Linux through the matching library) and increases the badge; the app can keep running in the system tray
- The unread badge is computed from `notifications`

### TS-11.2 Email

- Sent through the organization's **internal SMTP** (Exchange on-premises, Postfix...)
- The Dev environment uses Mailpit
- Multilingual templates, unsubscribe links per notification type

### TS-11.3 Mobile push (later phase, with the mobile app)

| Option | Description | Assessment |
| --- | --- | --- |
| A. FCM + APNs | The worker calls Google/Apple's APIs directly | The only way to push while the app is closed, especially on iOS. Send only an id and a short title, never sensitive content |
| B. No push | In-app notifications and email only | No external service, but users only see them when they open the app |
| C. Self-hosted Android (ntfy / UnifiedPush) + iOS through APNs | Less dependence on Google | More complex; iOS still needs APNs |

The MVP only has the desktop app, so this decision is **not needed yet**. When building the mobile app, choose A, B or C.

### TS-11.4 Priority and muted notifications

- `urgent` posts: high-priority push that is **always sent, even when the user has muted notifications or is in quiet hours** (the user settled the URS's open question 1 on 2026-11-29; implemented in CT-080)
- Quiet hours follow each person's time zone

### TS-11.5 Pipeline (CT-080)

- A use case only writes `notifications` rows (type, title, optional context, priority, target). Every row starts with a pending **in-app** delivery in `notification_deliveries` (one row per channel: status `Pending` / `Sent` / `Failed` / `Opened`, attempts, last error without content).
- An EF `SaveChanges` interceptor hands the ids of newly saved notifications to `INotificationPush`, so there is one path whoever writes them. In the `api` it sends the hub event `Notification` (`NotificationEvent`) to the user's own group `user:{id}` on `/hubs/feed` and marks the in-app delivery sent or failed. In the `worker` it sends the ids to the `api` over PostgreSQL `NOTIFY cone_notifications` (chunks of 100), like the feed signals of CT-031. Pushing is best effort; a notification that was not pushed stays in the person's list.
- New posts: publishing (now or scheduled) queues `PostNotificationJob` in Hangfire, which fans out in batches of 500 to the active members except the author. Each batch leaves out who already has the notification, so a retry never notifies anyone twice. Types: `post.published`, `post.important`, `post.urgent` (high priority, TS-11.4).
- Texts: one template per type in `Strings*.resx`, filled by `COne.Localization.NotificationTexts` (`{0}` title, `{1}` context). Clients render in their own language; email renders in the recipient's `Locale`.
- Email defaults (the user, 2026-11-29): urgent and important posts, @mentions, invitations and read reminders; normal posts stay in-app. Non-urgent email goes out as a digest every 15 minutes; urgent email is sent at once.
- Email (part 2): when `Email:Host` is set, the interceptor adds a pending **email** delivery to the notifications of those types, and queues `NotificationEmailJob.SendNowAsync` for high-priority ones. The recurring job `notification-email-digest` (every 15 minutes) queues one `SendDigestAsync` per person (at most 50 notifications per email) and requeues urgent email still pending after 2 minutes. MailKit sends over SMTP to the internal relay (ADR-0001); the text is in the recipient's `Locale`, links go to `Email:SiteUrl`.
- Failures: the job marks the deliveries `Failed` and throws, so Hangfire retries after 1, 5 and 15 minutes (TS-10); after 4 attempts the delivery stays failed and the Hangfire failed job is the dead letter.
- Unsubscribe: each type except `post.urgent` (TS-11.4) has a link to the web page `/notifications/email?type=…`, which asks before stopping (mail scanners open links). Stopped types are rows in `notification_opt_outs`; their email deliveries become `Skipped`. Api: `GET /api/me/email-subscriptions`, `PUT`/`DELETE /api/me/email-subscriptions/{type}`.
- Scaling (part 3): with `Realtime:Redis` set, hub messages go through the `cache` service (Valkey); only the replica holding the PostgreSQL advisory lock forwards Worker signals, so nobody gets an event twice. Hub clients use WebSockets without negotiation. See ADR-0007.

---

## TS-12. Calendar and reminders

- Recurring events are stored as an **RRULE** (RFC 5545) with their original time zone (IANA name, for example `Asia/Ho_Chi_Minh`)
- Occurrences are generated at query time; exceptions (one-off edits/cancellations) are stored in `event_exceptions`
- Reminder points are computed from the event's local time, then converted to UTC, so they stay right across daylight saving changes
- `.ics` export per RFC 5545; **no sync with Google Calendar/Outlook cloud** (out of scope). Internal CalDAV may be considered in phase 2
- People who RSVP'd "No" get no reminders

---

## TS-13. Search

- Engine: Meilisearch (light, enough for up to about 1 million documents); switch to OpenSearch at large scale
- Indexes: `posts`, `events`, `documents` (name, description, tags; file content added in phase 2)
- Vietnamese: also store a field without diacritics, so "thong bao" finds "thông báo"
- Permission filtering inside the query through `community_ids` / `allowed_user_ids` fields
- Asynchronous index updates through the queue, delay ≤ 30 seconds

---

## TS-14. Monitoring and logging

- JSON logs to stdout, collected by Loki through Promtail / Alloy
- Every request has a `correlation_id`, passed on to worker jobs
- Prometheus metrics: error rate, p95 latency, queue length, failed jobs, delivery failure rate per channel, disk space
- Grafana dashboards + alerts by internal email:
  - API error rate > 5% over 5 minutes
  - Queue backlog > 10,000 jobs
  - Disk space < 15% free
  - A container restarted > 3 times in 10 minutes
- Never log tokens, passwords or file contents

---

## TS-15. Backup and restore

| Data | How | Frequency | Kept |
| --- | --- | --- | --- |
| PostgreSQL | `pg_dump` (the `backup` container runs cron) | Daily + WAL archiving if a low RPO is needed | 30 days |
| SeaweedFS | Copy the volume to a second drive/server (`weed filer.backup` or rsync snapshots) | Daily | 30 days |
| Configuration | Compose files, Caddyfile, exported Keycloak realm | On every change | In Git |
| Secrets | Encrypted copy, stored offline | On every change | – |

- Backups are stored **off the application server** (NAS or a second server)
- Proposed targets: RPO 24 hours, RTO 4 hours (awaiting approval)
- Restore drill on Staging every quarter

---

## TS-16. Security

- OWASP ASVS level 2
- TLS 1.2+, HSTS, CSP, `X-Content-Type-Options`, `Referrer-Policy`
- Secrets through Docker/Podman secrets, never through environment variables that end up in logs, never committed
- Containers run as a non-root user, with a read-only file system where possible and unneeded capabilities dropped. As built (CT-111): every service in compose has `cap_drop: [ALL]` and `no-new-privileges`; capabilities added back are commented and allow-listed in `scripts/check-hardening.sh` (proxy: `NET_BIND_SERVICE`; ClamAV's entrypoint: `CHOWN`, `DAC_OVERRIDE`, `FOWNER`, `SETGID`, `SETUID`); proxy, web, api, worker and Valkey have read-only root file systems. Non-root: web, api, worker, Postgres (`999:999`), Valkey, Keycloak, Gotenberg. Root inside the container without capabilities: proxy (ports 80/443 and the root-owned `caddy_data` volume with the local CA), SeaweedFS and Meilisearch (root-owned existing volumes), ClamAV (drops to `clamav` itself). SeaweedFS's master, volume and filer ports have no authentication, so the store is only on `backend` and the internal `storage` network shared with the proxy, never on `edge`. `scripts/check-hardening.sh` enforces this in CI, and CI starts the whole stack to prove it runs.
- Headers and TLS (CT-111, Caddyfile): TLS 1.2 and 1.3 only; HSTS one year (`HSTS_MAX_AGE`, 0 in development), `nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy`, `Cross-Origin-Opener-Policy: same-origin`, no `Server` header, also on Caddy's own error answers. Content-Security-Policy per route: web app `script-src 'self'` (no inline scripts, so no `<ImportMap />`), inline styles allowed for Radzen, `frame-ancestors 'none'`, `form-action 'self'` plus `CONE_SITE_URL` (the redirect after sign-out's form post goes to Keycloak there); a web test blocks inline scripts and event handlers in pages; Api `default-src 'none'`; stored files (`/cone-uploads`, `/cone-previews`) without any script, form or framing, so an uploaded HTML or SVG file cannot run as COne; Keycloak keeps its own policy; the Hangfire dashboard allows inline scripts.
- Scanning: dependencies (CI), images (Trivy), SAST, DAST on Staging
- Rate limits at the proxy and the API; 429 with `Retry-After`
- Downloads blocked until the virus scan is done
- Penetration test before go-live

---

## TS-17. Performance and server sizing

Proposed targets, to be settled in CT-101:

| Metric | Target |
| --- | --- |
| API p95 | ≤ 500 ms |
| First page load | ≤ 2 seconds |
| Reminder fan-out to 10,000 people | ≤ 5 minutes |
| Maximum file size | 100 MB |

Preliminary server sizing for about 2,000 users, the whole stack on one machine:

| Resource | Minimum | Recommended |
| --- | --- | --- |
| CPU | 4 vCPU | 8 vCPU |
| RAM | 16 GB | 32 GB |
| Disk | 200 GB SSD | 500 GB SSD + a separate backup drive |

Larger scale: move `db`, `search`, `objectstore` to separate machines and add `api`/`worker` replicas.

**User machines (desktop app):** Windows 10 22H2 / Windows 11, 4 GB RAM, the .NET runtime bundled with the app (self-contained).

---

## TS-18. CI/CD

- Source on **GitHub**, CI with **GitHub Actions** (`.github/workflows/ci.yml`)
- Pipeline on every pull request: `dotnet format --verify-no-changes` → JavaScript helper tests (`node --test`) → build → tests (unit, architecture, desktop headless, integration with Testcontainers) → image build → Trivy
- Deployment to the internal server: a GitHub Actions **self-hosted runner** inside the internal network runs `compose pull && compose up -d`; Production needs approval (GitHub Environments)
- If GitHub may not connect into the internal network: CI only builds and pushes images; administrators run the deployment script themselves

## TS-21. Desktop app (priority 2, after the web)

- **Avalonia UI 11** + **CommunityToolkit.Mvvm**, MVVM, compiled bindings
- Calls the API with an HTTP client generated from the `api`'s OpenAPI (or shares the DTOs in `COne.Contracts`)
- Realtime through `Microsoft.AspNetCore.SignalR.Client`
- Local cache (SQLite) for the feed and calendar, so the app opens fast and can be read offline
- Packaging and self-update with **Velopack**: Windows installer (`Setup.exe`); the update feed is static files behind Caddy at `/updates`, no external service
- Installers signed with the organization's code-signing certificate to avoid SmartScreen warnings
- UI tests with `Avalonia.Headless.XUnit`: no display needed, run in CI

---

## TS-19. Out of scope because of the no-cloud rule

| URS requirement | Handling |
| --- | --- |
| FR-34 Connect to SharePoint/OneDrive/Google Drive | Dropped. Only considered if the organization has SharePoint on-premises |
| FR-47 Two-way sync with Google Calendar/Outlook | Sync dropped; `.ics` export kept. Internal CalDAV may be considered in phase 2 |
| FR-61 SMS, Zalo, Teams | Dropped, unless the organization has an internal SMS gateway |

---

## TS-22. Localization

Requirement: NFR-07. The MVP has Vietnamese (default) and English; the architecture allows more languages.

**General rules**
- Code, comments, identifiers, test data and documents: **English only**. User-facing text lives only in the translation files.
- Content written by users (posts, comments, community names) is not translated.
- The user's language is stored in `users.locale` (`vi`, `en`); used for email, notifications and the next sign-in (CT-012).

**Shared translations**
- Translation files are in the `COne.Localization` project: `src/COne.Localization/Resources/Strings.resx` (English, the neutral language) and `Strings.vi.resx`. Web and desktop share them, one file per language. Keys follow `<Area>_<Name>`, for example `Nav_Calendar`.
- `Languages`: the supported languages, Vietnamese by default. `Translations.Get(key, culture)`: looks up a string.
- The `COne.Localization.Tests` tests block missing translations: every `Strings.*.resx` file must have exactly the keys of `Strings.resx` and no empty values.

**Web**
- Razor: `@T["Nav_Calendar"]` (`Translator` is injected in `_Imports.razor`).
- Language order: cookie `.AspNetCore.Culture` → `Accept-Language` header → Vietnamese.
- Switching: `GET /culture/set?culture=en&redirectUri=/calendar` stores the cookie and reloads the page. Only local paths are allowed as redirect targets, to avoid open redirects.

**Desktop app**
- `Localization/Localizer`: looks up strings, switches language while running, and sets `CurrentCulture` so dates and numbers follow the chosen language.
- XAML: `Text="{l:Tr Nav_Calendar}"` (with `xmlns:l="using:COne.Desktop.Localization"`); text updates when the language changes.
- ViewModels: read `Localizer[key]` and listen to the `CultureChanged` event to refresh text.
- An unsupported language falls back to Vietnamese; a missing key shows `[Key]` so it is easy to spot.

**Adding a language**
1. Create `src/COne.Localization/Resources/Strings.<code>.resx` with every key.
2. Add the code to `Languages.Supported` and the key `Language_<code>` (the language's name in that language) to every file.
3. Server: add the code to the Api's supported languages (when the server part is built, see below).

**Server (when email/notifications are built, CT-108)**
- The Api uses `RequestLocalization` with the `Accept-Language` header for `ProblemDetails` error messages.
- Email and notifications use the recipient's `users.locale`, not the sender's.

## TS-23. Web app

See ADR-0005.

- Project `src/COne.Web`: Blazor Web App .NET 10, **Interactive Server** rendering, **Radzen.Blazor** components.
- Structure: `Components/App.razor` (HTML shell, Radzen theme), `Components/Routes.razor`, `Components/Layout/` (MainLayout, NavMenu, LanguagePicker), `Components/Pages/` (one file per page).
- **Rules**
  - Use Radzen components (RadzenDataGrid, RadzenTemplateForm, RadzenDialog...) before writing your own; style with `rz-*` utility classes and theme variables, keeping custom CSS small.
  - Components only display; business logic lives in the Api. Call the Api through the typed `HttpClient` and the DTOs in `COne.Contracts` (CT-017).
  - All display text through `@T["Key"]`.
  - Every new component or page has a bUnit test (`tests/COne.Web.Tests`); HTTP flows (cookies, redirects) are tested with `WebApplicationFactory`.
- **Deployment:** container `web` behind Caddy at `/`. Several instances need sticky sessions (`lb_policy cookie`), because Interactive Server keeps one SignalR connection per tab.
- **Browser support:** current Chrome, Edge, Firefox, Safari; screens from 768px (tablets) up.

## TS-20. Open technical questions

1. Which rich text editor library for Avalonia (TS-8)?
2. ~~Does the organization have AD/LDAP for Keycloak to federate with?~~ Settled: separate accounts in Keycloak, no AD.
3. Do users outside the internal network come in over VPN, or is the app opened to the internet (TS-5)?
4. Is there an internal CA to issue TLS certificates?
5. Docker or Podman for Production; does the organization need a Docker Desktop licence?
6. Is there an internal SMTP server?
7. Does the organization have a code-signing certificate for the desktop installer?
8. May a GitHub Actions self-hosted runner be placed inside the internal network for automatic deployment?
