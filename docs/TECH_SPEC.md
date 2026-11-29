# Đặc tả kỹ thuật – COne

- **Phiên bản:** 1.3 (bản nháp)
- **Ngày:** 2026-11-28
- **Tài liệu liên quan:** `URS.md` (yêu cầu nghiệp vụ), `tickets/` (kế hoạch thực hiện, mỗi ticket một file)
- **Mã mục:** mỗi mục có mã `TS-<số>` để ticket dẫn chiếu

---

## TS-1. Phạm vi và nguyên tắc

Tài liệu mô tả cách hiện thực các yêu cầu trong `URS.md`: kiến trúc, thành phần, triển khai, bảo mật và vận hành.

**Nguyên tắc bắt buộc**

1. **Không dùng cloud service.** Mọi thành phần tự host bằng container.
2. **Container runtime:** Docker Desktop hoặc Podman / Podman Desktop. Một bộ file compose chạy được trên cả hai.
3. **Dữ liệu nằm trong hạ tầng của tổ chức:** CSDL, file, log, backup.
4. **Không khóa vào một nhà cung cấp:** chỉ dùng phần mềm mã nguồn mở hoặc giao thức chuẩn (S3, OIDC, SMTP, iCalendar).

5. **Mã nguồn và CI đặt trên GitHub** (GitHub Actions). Đây chỉ là nơi chứa code và chạy build; ứng dụng và dữ liệu không chạy trên cloud.

**Client:** (1) **web** viết bằng Blazor + Radzen, làm trước; (2) **app desktop** C# (Avalonia UI), ưu tiên Windows, làm sau (ADR-0005). Mobile để giai đoạn sau, nên MVP không cần dịch vụ push của Google/Apple.

---

## TS-2. Kiến trúc tổng thể

```mermaid
flowchart LR
    B[Trình duyệt] -->|HTTPS + SignalR| RP[Reverse proxy<br/>Caddy]
    U[Desktop app<br/>Avalonia] -->|HTTPS + SignalR| RP
    RP --> WEB[Web app<br/>Blazor + Radzen]
    WEB -->|HTTP + token| API
    RP --> API[Backend API<br/>ASP.NET Core]
    RP --> UPD[Feed cập nhật app<br/>file tĩnh]
    RP --> KC[Keycloak]
    API --> PG[(PostgreSQL)]
    API --> S3[(SeaweedFS<br/>S3 API)]
    API --> SE[(Meilisearch)]
    PG --> WK[Worker<br/>Hangfire: job + lịch]
    WK --> PG
    WK --> SMTP[SMTP nội bộ]
    WK --> AV[ClamAV]
    WK --> GB[Gotenberg]
    KC --> LDAP[(AD / LDAP nội bộ)]
```

| Lớp | Thành phần | Vai trò |
| --- | --- | --- |
| Biên | Reverse proxy | TLS, định tuyến, nén, giới hạn kích thước request |
| Client | Web (Blazor + Radzen), app desktop (Avalonia) | Giao diện người dùng; cả hai chỉ gọi Api, nhận realtime qua SignalR |
| Ứng dụng | Backend API (ASP.NET Core, .NET 10) | REST API, SignalR hub |
| Xử lý nền | Worker | Job hẹn giờ, gửi thông báo, quét virus, sinh preview, cập nhật index |
| Dữ liệu | PostgreSQL, SeaweedFS, Meilisearch | Lưu trữ (kiêm hàng đợi job Hangfire), file, tìm kiếm |
| Danh tính | Keycloak | SSO qua OIDC, liên kết AD/LDAP nội bộ |

**Nguyên tắc thiết kế**

- API **stateless**: chạy được nhiều bản sao sau reverse proxy
- Mọi tác vụ nặng hoặc gửi hàng loạt đi qua hàng đợi, không chạy trong request
- Worker **idempotent**: chạy lại một job không tạo kết quả trùng

---

## TS-3. Danh mục container

| Service | Image (gợi ý) | Cổng nội bộ | Volume | Ghi chú |
| --- | --- | --- | --- | --- |
| `proxy` | `caddy:2` | 80, 443 (ra ngoài) | `caddy_data`, `caddy_config` | Duy nhất mở cổng ra ngoài |
| `web` | build từ `src/COne.Web/Dockerfile` | 8080 | – | Blazor Interactive Server; nhiều bản cần sticky session |
| `api` | build từ `src/COne.Api/Dockerfile` | 8080 | – | Stateless, scale ngang |
| `worker` | build từ `src/COne.Worker/Dockerfile` | – | – | Hangfire server: job hẹn giờ, gửi thông báo |
| `db` | `postgres:17` | 5432 | `pg_data` | Dữ liệu app + kho job Hangfire |
| `objectstore` | `chrislusf/seaweedfs` | 8333 (S3) | `seaweed_data` | API tương thích S3. Không dùng MinIO: bản community ngừng phát hành image từ 10/2025 và repo bị archive từ 2/2026 |
| `redis` (khi chạy > 1 bản `api`) | `redis:7` | 6379 | – | Backplane cho SignalR; bản 1 máy không cần |

**Realtime feed (CT-030):** hub `/hubs/feed` trên Api (`FeedHub`). Client gọi `JoinCommunity(communityId)` (kiểm `ReadPosts` như REST) rồi nhận `PostEvent` (`Published`/`Updated`/`Deleted`, chỉ có id, không có nội dung; client tải lại bài qua Api). Bài nháp không phát sự kiện.
Web chạy Blazor Server nên **server web** mở kết nối SignalR tới Api bằng access token của người dùng (mỗi phiên một kết nối, tự nối lại và vào lại nhóm), rồi cập nhật giao diện qua circuit sẵn có; trình duyệt không gọi Api trực tiếp. Desktop sẽ nối thẳng tới hub.
Job nền (Worker) báo thay đổi qua PostgreSQL `NOTIFY cone_feed` (CT-031); Api `LISTEN` kênh này và chuyển sự kiện vào hub, nên không cần thêm dịch vụ. Thông báo kiểu này là "cố gắng hết sức": mất một sự kiện chỉ khiến người đọc phải tải lại.
| `search` | `getmeili/meilisearch` | 7700 | `search_data` | Đổi sang OpenSearch nếu quy mô lớn |
| `auth` | `quay.io/keycloak/keycloak` | 8080 | dùng `db` (schema riêng) | |
| `antivirus` | `clamav/clamav` | 3310 | `clamav_db` | Tự cập nhật chữ ký virus |
| `preview` | `gotenberg/gotenberg` | 3000 | – | Chuyển Office sang PDF |
| `mail` (chỉ Dev) | `axllent/mailpit` | 1025, 8025 | – | Bắt email khi phát triển |
| `prometheus`, `grafana`, `loki` | image chính thức | 9090, 3000, 3100 | `*_data` | Giám sát, xem TS-14 |
| `backup` | `postgres:17` + script cron | – | `backup_data` | Xem TS-15 |

**Quy tắc image**

- Ghi rõ phiên bản (tag cố định hoặc digest), **không dùng `latest`**
- Image tự build: chạy bằng user không phải root, có `HEALTHCHECK`
- Lưu image trong registry nội bộ (Harbor / registry:2) hoặc GitHub Container Registry (private)

---

## TS-4. Triển khai với Docker Desktop / Podman

### TS-4.1 Cấu trúc file

```
deploy/
├── compose.yaml            # service dùng chung mọi môi trường
├── compose.dev.yaml        # Mailpit, mở cổng debug, mount source
├── compose.prod.yaml       # giới hạn tài nguyên, restart policy, số bản sao
├── .env.example            # biến môi trường mẫu, không chứa secret thật
├── secrets/                # secret thật, KHÔNG commit (có trong .gitignore)
└── Caddyfile
```

Chạy:

```bash
# Docker
docker compose -f compose.yaml -f compose.prod.yaml up -d
# Podman
podman compose -f compose.yaml -f compose.prod.yaml up -d
```

### TS-4.2 File compose

File thật nằm ở `deploy/compose.yaml` trong repo; khi tài liệu và file lệch nhau thì **file trong repo là chuẩn**. Quy tắc:

- Chỉ `proxy` có `ports`; mọi service khác chỉ nằm trong mạng `backend` (`internal: true`)
- Secret khai báo ở mục `secrets:` và đọc từ `/run/secrets/<tên>`; không đặt mật khẩu trong biến môi trường
- Mọi service có `healthcheck`; service phụ thuộc dùng `depends_on: { condition: service_healthy }`
- Image ghi tên đầy đủ (`docker.io/library/postgres:17`) và tag cố định
- Dữ liệu nằm trên named volume

### TS-4.3 Tương thích Docker và Podman

| Vấn đề | Cách xử lý |
| --- | --- |
| Podman chạy rootless không mở được cổng < 1024 | Map `8080:80`, `8443:443`, hoặc đặt `net.ipv4.ip_unprivileged_port_start=80` trên máy chủ |
| SELinux chặn bind mount (Fedora, RHEL) | Thêm hậu tố `:Z` hoặc `:z` cho volume bind mount |
| `depends_on.condition` | Cần `podman compose` dùng provider `docker-compose` v2, hoặc `podman-compose` ≥ 1.1; kiểm thử cả hai |
| Tên image ngắn | Luôn ghi đầy đủ registry, ví dụ `docker.io/library/postgres:16.4` |
| Tự khởi động khi bật máy chủ (Podman) | Sinh Quadlet / systemd unit từ compose, hoặc `restart: unless-stopped` với `podman-restart.service` |
| Hiệu năng volume trên macOS/Windows | Dùng named volume thay cho bind mount cho dữ liệu |

### TS-4.4 Môi trường

| Môi trường | Nơi chạy | Ghi chú |
| --- | --- | --- |
| Dev | Máy lập trình viên, Docker Desktop hoặc Podman Desktop | `compose.dev.yaml`, dữ liệu mẫu |
| Staging | Máy chủ Linux nội bộ, Docker Engine hoặc Podman | Cấu hình giống Production, dữ liệu giả |
| Production | Máy chủ Linux nội bộ, Docker Engine hoặc Podman | `compose.prod.yaml`, backup bật |

**Lưu ý:** Docker Desktop và Podman Desktop là công cụ cho máy trạm. Production nên chạy Docker Engine hoặc Podman trên Linux, dùng chung file compose. Docker Desktop cần giấy phép trả phí với tổ chức trên 250 nhân viên hoặc doanh thu trên 10 triệu USD/năm; Podman miễn phí.

### TS-4.5 Quy trình phát hành

1. CI build image, gắn tag theo phiên bản (`1.4.0`) và commit SHA
2. Quét lỗ hổng image (Trivy); có lỗi Critical thì dừng
3. Đẩy image lên registry nội bộ
4. Trên máy chủ: cập nhật tag trong `.env`, chạy `compose pull` rồi `compose up -d`
5. Migration CSDL chạy tự động trong một job riêng trước khi `api` khởi động
6. Rollback: đổi tag về bản trước, chạy lại `compose up -d`; migration phải tương thích ngược ít nhất 1 phiên bản

---

## TS-5. Mạng, reverse proxy, TLS

- Chỉ `proxy` mở cổng ra ngoài; mạng `backend` khai báo `internal: true`
- Định tuyến: `/api` và `/hubs` (SignalR) → `api`, `/auth` → `auth`, `/updates` → feed cập nhật app desktop, mọi đường dẫn còn lại → `web`
- TLS: chứng chỉ từ CA nội bộ của tổ chức; không có CA thì Caddy tự sinh (`tls internal`) và phân phối CA root cho máy người dùng
- Ép HTTPS, bật HSTS, chỉ TLS 1.2 trở lên
- Giới hạn kích thước body bằng dung lượng file tối đa (TS-9)
- Người dùng ngoài mạng nội bộ: dùng VPN, hoặc mở proxy ra Internet qua firewall của tổ chức (chờ quyết định)

---

## TS-6. Xác thực và phân quyền

### TS-6.1 Đăng nhập

- **Keycloak** là Identity Provider, ứng dụng kết nối qua **OpenID Connect**
- Keycloak liên kết (User Federation) với **AD/LDAP nội bộ**; nếu tổ chức không có AD, dùng tài khoản nội bộ của Keycloak
- Web: Authorization Code + PKCE ở phía server `COne.Web` (mô hình BFF), cookie phiên `HttpOnly`, token không xuống trình duyệt (CT-017)
- App desktop: Authorization Code + PKCE, mở trình duyệt hệ thống và nhận kết quả qua redirect loopback (`http://127.0.0.1:<port>`), thư viện `Duende.IdentityModel.OidcClient`
- Access token ≤ 1 giờ, refresh token ≤ 8 giờ (cấu hình được)
- Refresh token lưu mã hóa: DPAPI trên Windows, Keychain trên macOS, libsecret trên Linux
- MFA (GĐ2): bật OTP sẵn có của Keycloak

**Cấu hình đã làm (CT-010)**
- Realm `cone` import từ `deploy/keycloak/import/cone-realm.json` khi khởi động lần đầu. Client: `cone-web` (bí mật, PKCE), `cone-desktop` (công khai, PKCE, redirect loopback), `cone-api` (chỉ làm audience).
- Access token 15 phút, phiên hết hạn sau 8 giờ không dùng, refresh token chỉ dùng một lần. Tắt tự đăng ký.
- Api kiểm tra JWT bằng `Microsoft.AspNetCore.Authentication.JwtBearer`. Trong mạng container, khóa ký lấy từ `http://auth:8080`, còn issuer là địa chỉ công khai `CONE_SITE_URL`.
- **Mặc định mọi endpoint bắt đăng nhập** (fallback policy). Chỉ health, meta và OpenAPI (môi trường Dev) cho truy cập ẩn danh.
- **Domain email được phép** cấu hình bằng `Authentication:AllowedEmailDomains` (mặc định `tma.com.vn`), kiểm tra ở mỗi lần gọi `GET /api/me`. So khớp chính xác, không phân biệt hoa thường: `tma.com.vn` không cho phép `mail.tma.com.vn`. Thêm domain bằng biến môi trường `Authentication__AllowedEmailDomains__1=...`.
- `GET /api/me`: lần đầu đăng nhập thì tạo user từ claim `sub`, `email`, `name`.
- **Tài khoản riêng trong Keycloak, không kết nối AD/LDAP** (người dùng chốt ngày 2026-11-28). **Quản trị viên tạo tài khoản**, tắt tự đăng ký (người dùng chốt ngày 2026-11-28).
- Mật khẩu: tối thiểu 12 ký tự, không trùng tên đăng nhập hay email, không dùng lại 3 mật khẩu gần nhất. Khóa tài khoản tạm thời sau 10 lần sai.
- Quên mật khẩu: gửi email qua SMTP nội bộ (cấu hình trong realm, mục Email).
- Sau này muốn dùng AD vẫn được: bật User federation trong Keycloak, không cần sửa code.

**Đăng nhập web (CT-017, mô hình BFF)**
- `COne.Web` dùng OpenID Connect (code + PKCE, client `cone-web` có secret). Trình duyệt chỉ giữ cookie `cone.auth` (`HttpOnly`, `SameSite=Lax`, hết hạn sau 8 giờ không dùng).
- Access token, refresh token và id token nằm trong `TokenStore` (bộ nhớ của server), theo khóa phiên ngẫu nhiên lưu trong cookie. Web khởi động lại thì người dùng đăng nhập lại; chạy nhiều bản `web` thì dùng sticky session.
- Ngay sau khi Keycloak xác thực, web gọi `GET /api/me`: Api tạo user nếu là lần đầu và kiểm tra domain email. Domain không được phép thì chuyển tới `/account/denied`. Nếu trình duyệt chưa có cookie ngôn ngữ, lấy theo `users.locale`.
- `IConeApiClient` gắn access token vào mọi lời gọi Api và tự làm mới token trước khi hết hạn 60 giây. Refresh token chỉ dùng được một lần, nên việc làm mới được tuần tự hóa.
- Đăng xuất: `POST /account/logout` (có antiforgery) xóa cookie, xóa token và kết thúc phiên Keycloak (gửi `id_token_hint`).
- Mọi trang mặc định bắt đăng nhập; ẩn danh chỉ có `/account/login`, `/account/denied`, `/culture/set`, `/health/live` và file tĩnh.
- Sau Caddy: bật `ASPNETCORE_FORWARDEDHEADERS_ENABLED` để redirect URI dùng `https`.

### TS-6.2 Phân quyền

- Vai trò hệ thống (Admin) nằm trong Keycloak; vai trò theo community nằm trong CSDL ứng dụng
- Mỗi API kiểm quyền qua một lớp policy dùng chung: `can(user, action, resource)`
- Ma trận quyền: mục TS-6.3 (đã duyệt ngày 2026-11-28)

### TS-6.3 Ma trận quyền (đã duyệt ngày 2026-11-28)

**Hiện thực (CT-011):**
- Bảng quyền: `COne.Domain.Communities.PermissionMatrix`, danh sách thao tác: `CommunityPermission`. Test `PermissionMatrixTests` ghi lại bảng dưới đây độc lập với code: khi đổi quyền, sửa cả bảng này, code và test.
- Kiểm quyền: `CommunityAuthorizer` (Application). Endpoint của community gắn `.RequireCommunityPermission(CommunityPermission.X)`; filter đọc `{communityId}` và `{channelId}` từ route, trả 404 hoặc 403 theo quy tắc ở cuối mục.
- Admin hệ thống: realm role `cone-admin` trong Keycloak (claim `realm_access.roles`).
- Quy tắc "của mình" (sửa hoặc xóa nội dung do chính mình tạo) và "xóa ai" (`PermissionMatrix.CanRemoveMember`) do từng use case kiểm tra.

Ký hiệu: ✓ được phép · – không được · "của mình" là chỉ với nội dung do chính người đó tạo. **Admin** (vai trò hệ thống trong Keycloak) được làm mọi việc ở mọi community.

| Thao tác | Owner | Moderator | Member | Guest | Chưa tham gia |
| --- | --- | --- | --- | --- | --- |
| **Community** | | | | | |
| Xem community công khai | ✓ | ✓ | ✓ | ✓ | ✓ (xem và tự tham gia) |
| Xem community riêng tư / chỉ mời | ✓ | ✓ | ✓ | ✓ | Riêng tư: chỉ thấy tên, xin tham gia. Chỉ mời: không thấy |
| Sửa thông tin, chế độ hiển thị, lưu trữ community | ✓ | – | – | – | – |
| Tạo, sửa, sắp xếp, lưu trữ kênh | ✓ | ✓ | – | – | – |
| Bật/tắt "Member được đăng bài" cho kênh | ✓ | ✓ | – | – | – |
| Mời, duyệt yêu cầu tham gia | ✓ | ✓ | – | – | – |
| Xóa thành viên | ✓ | ✓ (chỉ Member, Guest) | – | – | – |
| Đổi vai trò thành viên | ✓ | – | – | – | – |
| Rời community | ✓ (trừ Owner cuối cùng) | ✓ | ✓ | ✓ | – |
| **Thông báo** | | | | | |
| Đọc, xác nhận đã đọc | ✓ | ✓ | ✓ | ✓ | – |
| Đăng bài | ✓ | ✓ | Khi kênh cho phép | – | – |
| Đặt mức Quan trọng | ✓ | ✓ | Khi kênh cho phép | – | – |
| Đặt mức Khẩn, ghim bài, hẹn giờ đăng | ✓ | ✓ | – | – | – |
| Sửa, xóa bài | ✓ | ✓ | Của mình | – | – |
| Xem thống kê người đã đọc | ✓ | ✓ | Bài của mình | – | – |
| **Tương tác** | | | | | |
| Bình luận, reaction | ✓ | ✓ | ✓ | – | – |
| Xóa bình luận | ✓ | ✓ | Của mình | – | – |
| Báo cáo vi phạm | ✓ | ✓ | ✓ | ✓ | – |
| Xử lý báo cáo vi phạm | ✓ | ✓ | – | – | – |
| **Tài liệu** | | | | | |
| Xem, tải tài liệu | ✓ | ✓ | ✓ | ✓ (trừ thư mục bị giới hạn) | – |
| Tải lên tài liệu | ✓ | ✓ | ✓ | – | – |
| Tạo, đổi tên, xóa thư mục; giới hạn quyền thư mục | ✓ | ✓ | – | – | – |
| Xóa tài liệu | ✓ | ✓ | Của mình | – | – |
| Tạo link chia sẻ | ✓ | ✓ | – | – | – |
| **Lịch** | | | | | |
| Xem sự kiện, RSVP | ✓ | ✓ | ✓ | ✓ | – |
| Tạo, sửa, hủy sự kiện | ✓ | ✓ | – | – | – |
| **Quản trị hệ thống** | | | | | |
| Xem audit log, cấu hình hệ thống, quản lý người dùng | Chỉ Admin | | | | |

Quy tắc chung:
- Guest hết hạn (`expires_at`) thì coi như chưa tham gia.
- Không có quyền thì Api trả 403. Không tìm thấy, hoặc người dùng không được thấy community, thì trả 404 (không để lộ là community có tồn tại).

---

## TS-7. Dữ liệu

### TS-7.1 Thực thể chính

| Nhóm | Bảng |
| --- | --- |
| Người dùng | `users`, `user_settings`, `devices` |
| Community | `communities`, `channels`, `memberships`, `join_requests` |
| Nội dung | `posts`, `post_reads`, `post_attachments`, `comments`, `reactions`, `bookmarks` |
| Tài liệu | `folders`, `documents`, `document_permissions`, `share_links` |
| Lịch | `events`, `event_exceptions`, `event_audiences`, `reminders`, `rsvps` |
| Thông báo | `notifications`, `notification_deliveries`, `notification_preferences` |
| Quản trị | `reports`, `audit_logs`, `system_settings` |

### TS-7.1b Sơ đồ quan hệ (ERD, MVP)

```mermaid
erDiagram
    users ||--o{ memberships : "tham gia"
    communities ||--o{ memberships : "có"
    communities ||--o{ channels : "chia thành"
    channels ||--o{ posts : "chứa"
    users ||--o{ posts : "viết"
    posts ||--o{ post_reads : "được đọc"
    posts ||--o{ attachments : "đính kèm"
    posts ||--o{ comments : "có"
    comments ||--o{ comments : "trả lời"
    communities ||--o{ folders : "có"
    folders ||--o{ folders : "thư mục con"
    folders ||--o{ documents : "chứa"
    communities ||--o{ events : "tổ chức"
    events ||--o{ event_exceptions : "ngoại lệ"
    events ||--o{ reminders : "nhắc"
    events ||--o{ rsvps : "phản hồi"
    users ||--o{ rsvps : "trả lời"
    users ||--o{ notifications : "nhận"
```

- `reactions` gắn vào bài hoặc bình luận qua `target_type` + `target_id` (không có khóa ngoại).
- `audit_logs` không có khóa ngoại, để bản ghi còn lại khi đối tượng đã bị xóa.
- Bảng phụ chưa có ở MVP lõi (`bookmarks`, `join_requests`, `share_links`, `document_permissions`, `event_audiences`, `notification_deliveries`, `notification_preferences`, `reports`, `system_settings`, `user_settings`, `devices`): ticket tính năng tạo khi cần.

### TS-7.2 Quy tắc

- Khóa chính UUID v7 (sắp xếp được theo thời gian)
- Mọi cột thời gian kiểu `timestamptz`, lưu **UTC**
- Soft delete (`deleted_at`) cho `posts`, `documents`, `events`, `comments`
- Encoding UTF-8 đầy đủ để lưu emoji
- Migration quản lý bằng công cụ (Flyway / EF Migrations / Prisma...), có trong repo
- `audit_logs` chỉ cho phép INSERT (thu hồi quyền UPDATE/DELETE ở mức CSDL)

---

## TS-8. Nội dung, định dạng, emoji

- **Đã chốt (ADR-0006, 2026-11-29):** soạn kiểu Word bằng `RadzenHtmlEditor`, lưu **HTML đã lọc** theo whitelist; bản chữ thuần sinh từ HTML cho tìm kiếm, xem trước, email text
- Web: component `RichTextEditor` (bọc `RadzenHtmlEditor`, bộ công cụ theo hồ sơ `Full`/`Comment`) và `RichTextView` (hiển thị HTML đã lọc, cùng CSS với vùng soạn)
- Phím tắt Ctrl/Cmd + B, I, U (trình duyệt), Ctrl/Cmd + K (chèn link); gõ nhanh `# `, `## `, `### `, `- `, `1. `, `> `, ```` ``` ````, `**chữ**` (module `wwwroot/js/cone-editor.js`)
- Nội dung dán vào editor được Api lọc ngay (`POST /api/content/clean`), bỏ style lạ từ Word/trình duyệt
- App desktop: chọn thư viện hiển thị và soạn HTML cho Avalonia trong ADR riêng (sprint 9)
- Thư viện xử lý: HtmlSanitizer (lọc, dựa trên AngleSharp)
- Sanitize phía server theo whitelist thẻ/thuộc tính; chặn `script`, `iframe`, `on*`, `javascript:`
- Bộ công cụ: đậm, nghiêng, gạch chân, gạch ngang, màu chữ, highlight, H1–H3, danh sách, bảng, trích dẫn, code, link
- Bình luận dùng bộ công cụ rút gọn: đậm, nghiêng, link, code inline
- Emoji lưu dạng **Unicode**; app desktop đóng gói sẵn font emoji màu (ví dụ Noto Color Emoji) để hiển thị đồng nhất, không tải từ CDN ngoài
- Web (CT-041): font **Noto Color Emoji** (OFL) đóng gói trong `wwwroot/fonts/noto-color-emoji/`, chia theo `unicode-range` nên trình duyệt chỉ tải phần chứa emoji đang hiện; font nằm cuối `--rz-text-font-family` nên chữ thường vẫn dùng font theme. Dữ liệu emoji (tên tiếng Anh và tiếng Việt, nhóm, màu da, shortcode) lấy từ `emojibase-data` (MIT), sinh bằng `scripts/emoji/build-emoji-assets.py` vào `wwwroot/emoji/emoji-data.json`; chỉ tải khi mở bảng chọn hoặc gõ `:`
- Bảng chọn và gợi ý `:ten:` chạy hoàn toàn trên trình duyệt (`cone-emoji.js`, logic thuần ở `cone-emoji-core.js` có test `node --test` trong CI). "Dùng gần đây" và màu da đã chọn lưu ở `localStorage` của trình duyệt (tiện ích cho từng máy, không đồng bộ giữa máy)
- Bình luận (CT-042): hồ sơ `Comment` tự biến địa chỉ `http(s)://...` hoặc `www....` gõ trong chữ thành link (không đụng chữ trong `<code>` hay link có sẵn). Dưới bình luận hiện tiêu đề trang của tối đa 3 link qua `POST /api/content/link-previews` (giới hạn 30 lần/phút/người). Api lấy tiêu đề có chặn SSRF: kiểm địa chỉ sau khi phân giải DNS trong `ConnectCallback` cho mọi kết nối kể cả chuyển hướng; địa chỉ nội bộ chỉ cho tên miền trong `LinkPreview:InternalHosts`; loopback, link-local, multicast luôn bị chặn; không dùng proxy (xem `docs/runbook.md` mục 3)
- CSDL: database tạo với `--encoding=UTF8` (mặc định của image postgres, ghi rõ trong compose); có test kiểm tra
- Mức độ thông báo: enum `normal | important | urgent` trên `posts`

---

## TS-9. Lưu trữ file

**Luồng upload**

```mermaid
sequenceDiagram
    participant C as Client
    participant A as API
    participant M as SeaweedFS (S3)
    participant W as Worker
    C->>A: Xin URL upload (tên, kích thước, loại)
    A->>A: Kiểm quyền, kiểm đuôi file, kích thước
    A-->>C: Pre-signed URL (hết hạn 15 phút)
    C->>M: Upload trực tiếp (multipart nếu > 50 MB)
    C->>A: Báo upload xong
    A->>W: Đưa job vào hàng đợi
    W->>M: Đọc file
    W->>W: Quét ClamAV
    alt Sạch
        W->>W: Sinh preview qua Gotenberg, cập nhật index
        W->>A: Trạng thái = sẵn sàng
    else Nhiễm
        W->>M: Chuyển sang bucket cách ly
        W->>A: Trạng thái = bị chặn, gửi cảnh báo
    end
```

- Lưu trữ qua **API S3** (thư viện `AWSSDK.S3` chỉ dùng làm client giao thức S3, không gọi dịch vụ AWS); mặc định SeaweedFS, có thể đổi sang Garage hoặc kho S3 nội bộ khác mà không sửa code
- Bucket: `cone-uploads` (file gốc), `cone-previews`, `cone-quarantine` (tên cấu hình được, `Storage:*Bucket`). Api tự tạo bucket khi khởi động (thử lại khi kho chưa sẵn sàng)
- **Đường đi của pre-signed URL (CT-005):** Api ký URL theo địa chỉ công khai `Storage:PublicUrl` (= `CONE_SITE_URL`), kiểu path-style `https://<site>/cone-uploads/<key>?X-Amz-...`.
  Caddy chuyển `/cone-uploads/*` và `/cone-previews/*` sang `objectstore:8333`, giữ nguyên Host, nên chữ ký vẫn khớp. Cùng origin với web nên trình duyệt không cần CORS và đọc được header `ETag` của từng phần. Bucket `cone-quarantine` không bao giờ được mở ra ngoài
- Api nói chuyện với kho qua `Storage:ServiceUrl` (`http://objectstore:8333`); khóa truy cập đọc từ secret `seaweedfs_s3_config` (`Storage:CredentialsFile`), không nằm trong biến môi trường
- Key: `{mục đích}/{communityId}/{userId}/{id ngẫu nhiên}{.đuôi}`. Api kiểm key khi "báo upload xong" mà không cần lưu trạng thái phiên upload; tên file gốc lưu ở bảng của tính năng (tài liệu, file đính kèm)
- Upload một lần khi file ≤ `Storage:Limits:MultipartThresholdBytes` (50 MB); lớn hơn thì multipart, mỗi phần `PartSizeBytes` (16 MB). URL upload hết hạn sau 15 phút
- Pre-signed PUT không chặn được kích thước, nên bước "báo upload xong" đọc lại kích thước và loại file trong kho; vượt giới hạn thì xóa file và trả `413`/`415`
- Mã hóa at-rest: mã hóa ổ đĩa của máy chủ (LUKS / BitLocker), xem `docs/runbook.md`; cân nhắc mã hóa phía ứng dụng cho file nhạy cảm
- Tải file qua pre-signed URL hết hạn sau 5 phút, cấp sau khi kiểm quyền. Ảnh bìa community có URL trong mọi response community (ai thấy community thì thấy ảnh bìa)
- Dung lượng file tối đa và danh sách đuôi bị chặn: hiện cấu hình bằng `Storage:Limits:MaxFileSizeBytes` (tạm 100 MB) và `Storage:Limits:BlockedExtensions`; sẽ chuyển vào `system_settings` và chốt giá trị ở CT-101. Ảnh bìa: tối đa 5 MB, PNG/JPEG/WebP/GIF

---

## TS-10. Hàng đợi và job hẹn giờ

| Loại job | Kích hoạt | Ghi chú |
| --- | --- | --- |
| Đăng bài hẹn giờ | Thời điểm hẹn | Sai lệch ≤ 1 phút |
| Nhắc lịch | Từng mốc nhắc của từng occurrence | Tính theo UTC |
| Fan-out thông báo | Có bài/sự kiện mới | Chia lô 500 người/job |
| Quét virus, preview | Upload xong | |
| Cập nhật search index | Tạo/sửa/xóa nội dung | |
| Dọn dẹp | Hằng ngày | Link chia sẻ hết hạn, token thiết bị cũ |

- Dùng **Hangfire** với kho PostgreSQL: vừa là hàng đợi vừa là scheduler, không cần RabbitMQ cho MVP; dashboard Hangfire chỉ mở cho Admin qua proxy
- Retry có backoff: 1, 5, 15 phút; sau 3 lần chuyển trạng thái Failed và cảnh báo
- Khóa idempotency: `(notification_id, user_id, channel)`

**Hiện thực (CT-006)**

- Hangfire 1.8 + `Hangfire.PostgreSql`, schema `hangfire` trong CSDL `cone`. **Worker** chạy server Hangfire và tạo/nâng cấp schema khi khởi động; **Api** chỉ đưa job vào hàng đợi và mở dashboard. Chạy nhiều container worker được: job lấy ra bằng khóa dòng (`FOR UPDATE SKIP LOCKED`) nên mỗi job chỉ một worker chạy
- Job hẹn giờ: server quét mỗi 15 giây (sai lệch tối đa khoảng 15 giây, trong mức 1 phút). Job mới bắt đầu trong khoảng 2 giây (`QueuePollInterval`)
- Retry toàn cục: 3 lần sau 1, 5, 15 phút rồi Failed; khi Failed ghi log mức Error (EventId 6001) để giám sát cảnh báo (TS-14). Admin chạy lại job từ dashboard
- Port `IBackgroundJobs` (Enqueue, Schedule, Cancel) trong Application; tham số job là id, không phải entity
- Idempotency: `IIdempotencyStore.RunOnceAsync(key, ...)` ghi khóa vào bảng `job_idempotency_keys` (khóa chính, `ON CONFLICT DO NOTHING`); việc lỗi thì trả khóa lại để lần retry làm tiếp. Job hằng ngày `cleanup-idempotency-keys` xóa khóa cũ hơn 30 ngày
- Dashboard: `/ops/jobs` trên Api, chỉ Admin (realm role `cone-admin`). Đăng nhập Keycloak bằng client `cone-web` (redirect `/ops/signin-oidc`) vào cookie riêng `cone.ops` chỉ dùng cho `/ops`; bearer token không mở được dashboard
- Nhiều worker chạy song song không xử lý trùng (Hangfire tự khóa job qua PostgreSQL)

---

## TS-11. Thông báo

### TS-11.1 Trong app

- **SignalR** hub trong `api`; app desktop giữ kết nối và tự kết nối lại
- Nhiều bản sao `api`: dùng Redis backplane
- Khi có thông báo mới, app hiện **toast của hệ điều hành** (Windows App Notifications; macOS/Linux qua thư viện tương ứng) và tăng badge; app có thể chạy nền ở khay hệ thống
- Badge chưa đọc tính từ `notifications`

### TS-11.2 Email

- Gửi qua **SMTP nội bộ** của tổ chức (Exchange on-premise, Postfix...)
- Môi trường Dev dùng Mailpit
- Template đa ngôn ngữ, link hủy nhận theo loại thông báo

### TS-11.3 Push mobile (giai đoạn sau, khi làm app mobile)

| Phương án | Mô tả | Đánh giá |
| --- | --- | --- |
| A. FCM + APNs | Worker gọi trực tiếp API của Google/Apple | Cách duy nhất để push hoạt động khi app đóng, đặc biệt trên iOS. Chỉ gửi ID và tiêu đề ngắn, không gửi nội dung nhạy cảm |
| B. Không push | Chỉ thông báo trong app và email | Không cần dịch vụ ngoài, nhưng người dùng chỉ thấy khi mở app |
| C. Android tự host (ntfy / UnifiedPush) + iOS qua APNs | Giảm phụ thuộc Google | Phức tạp hơn; iOS vẫn cần APNs |

MVP chỉ có app desktop nên **chưa cần** quyết định này. Khi làm app mobile, chọn A, B hoặc C.

### TS-11.4 Ưu tiên và tắt thông báo

- Bài `urgent`: push mức ưu tiên cao và **luôn được gửi, kể cả khi người dùng đã tắt thông báo hoặc đang trong giờ yên lặng** (người dùng chốt câu hỏi mở số 1 của URS ngày 2026-11-29; làm trong CT-080)
- Giờ yên lặng tính theo múi giờ của từng người

---

## TS-12. Lịch và nhắc lịch

- Sự kiện lặp lưu theo **RRULE** (RFC 5545) cùng múi giờ gốc (tên IANA, ví dụ `Asia/Ho_Chi_Minh`)
- Occurrence sinh khi truy vấn; ngoại lệ (sửa/hủy một lần) lưu ở `event_exceptions`
- Mốc nhắc tính từ giờ địa phương của sự kiện rồi đổi sang UTC, nên đúng qua chuyển giờ mùa hè
- Xuất `.ics` theo RFC 5545; **không đồng bộ với Google Calendar/Outlook cloud** (ngoài phạm vi). Có thể cân nhắc CalDAV nội bộ ở GĐ2
- Người đã RSVP "Không" không nhận nhắc

---

## TS-13. Tìm kiếm

- Engine: Meilisearch (nhẹ, đủ cho dưới khoảng 1 triệu tài liệu); đổi sang OpenSearch khi quy mô lớn
- Index: `posts`, `events`, `documents` (tên, mô tả, tag; GĐ2 thêm nội dung file)
- Tiếng Việt: lưu thêm trường đã bỏ dấu để tìm "thong bao" ra "thông báo"
- Lọc quyền ngay trong query bằng trường `community_ids` / `allowed_user_ids`
- Cập nhật index bất đồng bộ qua hàng đợi, độ trễ ≤ 30 giây

---

## TS-14. Giám sát và logging

- Log JSON ra stdout, Loki thu thập qua Promtail / Alloy
- Mỗi request có `correlation_id`, truyền sang job của worker
- Metric Prometheus: tỷ lệ lỗi, độ trễ p95, độ dài hàng đợi, số job lỗi, tỷ lệ gửi thất bại theo kênh, dung lượng ổ đĩa
- Grafana dashboard + cảnh báo qua email nội bộ:
  - Tỷ lệ lỗi API > 5% trong 5 phút
  - Hàng đợi tồn > 10.000 job
  - Ổ đĩa còn < 15%
  - Container khởi động lại > 3 lần trong 10 phút
- Không log token, mật khẩu, nội dung file

---

## TS-15. Sao lưu và khôi phục

| Dữ liệu | Cách sao lưu | Tần suất | Giữ |
| --- | --- | --- | --- |
| PostgreSQL | `pg_dump` (container `backup` chạy cron) | Hằng ngày + WAL archiving nếu cần RPO thấp | 30 ngày |
| SeaweedFS | Sao chép volume sang ổ/máy chủ thứ hai (`weed filer.backup` hoặc rsync snapshot) | Hằng ngày | 30 ngày |
| Cấu hình | File compose, Caddyfile, realm Keycloak export | Mỗi lần thay đổi | Theo Git |
| Secret | Bản sao mã hóa, lưu ngoại tuyến | Mỗi lần thay đổi | – |

- Backup lưu **ngoài máy chủ chạy ứng dụng** (NAS hoặc máy chủ thứ hai)
- Mục tiêu đề xuất: RPO 24 giờ, RTO 4 giờ (chờ duyệt)
- Diễn tập khôi phục trên Staging mỗi quý

---

## TS-16. Bảo mật

- Theo OWASP ASVS mức 2
- TLS 1.2+, HSTS, CSP, `X-Content-Type-Options`, `Referrer-Policy`
- Secret qua Docker/Podman secrets, không qua biến môi trường in log, không commit
- Container chạy user không phải root, file system chỉ đọc khi có thể, bỏ capability không cần
- Quét: dependency (CI), image (Trivy), SAST, DAST trên Staging
- Rate limit ở proxy và API; trả 429 kèm `Retry-After`
- Chặn tải file trước khi quét virus xong
- Pentest trước go-live

---

## TS-17. Hiệu năng và cấu hình máy chủ

Mục tiêu đề xuất, chờ chốt ở CT-101:

| Chỉ số | Mục tiêu |
| --- | --- |
| API p95 | ≤ 500 ms |
| Tải trang đầu | ≤ 2 giây |
| Fan-out nhắc lịch cho 10.000 người | ≤ 5 phút |
| Dung lượng file tối đa | 100 MB |

Cấu hình máy chủ sơ bộ cho khoảng 2.000 người dùng, chạy toàn bộ stack trên một máy:

| Tài nguyên | Tối thiểu | Khuyến nghị |
| --- | --- | --- |
| CPU | 4 vCPU | 8 vCPU |
| RAM | 16 GB | 32 GB |
| Ổ đĩa | 200 GB SSD | 500 GB SSD + ổ riêng cho backup |

Quy mô lớn hơn: tách `db`, `search`, `objectstore` sang máy riêng, tăng số bản sao `api`/`worker`.

**Máy người dùng (app desktop):** Windows 10 22H2 / Windows 11, 4 GB RAM, .NET runtime đóng gói kèm app (self-contained).

---

## TS-18. CI/CD

- Mã nguồn trên **GitHub**, CI bằng **GitHub Actions** (`.github/workflows/ci.yml`)
- Pipeline mỗi pull request: `dotnet format --verify-no-changes` → build → test (unit, architecture, desktop headless, integration với Testcontainers) → build image → Trivy
- Deploy lên máy chủ nội bộ: GitHub Actions **self-hosted runner** đặt trong mạng nội bộ, chạy `compose pull && compose up -d`; Production cần phê duyệt (GitHub Environments)
- Nếu không cho GitHub kết nối vào mạng nội bộ: CI chỉ build và đẩy image; quản trị viên tự chạy script deploy

## TS-21. App desktop (ưu tiên 2, làm sau web)

- **Avalonia UI 11** + **CommunityToolkit.Mvvm**, mô hình MVVM, compiled binding
- Gọi API bằng HTTP client sinh từ OpenAPI của `api` (hoặc dùng chung DTO trong `COne.Contracts`)
- Realtime qua `Microsoft.AspNetCore.SignalR.Client`
- Cache cục bộ (SQLite) cho feed và lịch để mở app nhanh, đọc được khi mất mạng
- Đóng gói và tự cập nhật bằng **Velopack**: bộ cài Windows (`Setup.exe`), feed cập nhật là file tĩnh đặt sau Caddy tại `/updates`, không cần dịch vụ ngoài
- Ký số file cài đặt bằng chứng thư code signing của tổ chức để tránh cảnh báo SmartScreen
- Test giao diện bằng `Avalonia.Headless.XUnit`: chạy không cần màn hình, chạy được trong CI

---

## TS-19. Ngoài phạm vi do không dùng cloud

| Yêu cầu URS | Xử lý |
| --- | --- |
| FR-34 Kết nối SharePoint/OneDrive/Google Drive | Bỏ. Chỉ cân nhắc nếu tổ chức có SharePoint on-premise |
| FR-47 Đồng bộ 2 chiều Google Calendar/Outlook | Bỏ phần đồng bộ; giữ xuất `.ics`. GĐ2 cân nhắc CalDAV nội bộ |
| FR-61 SMS, Zalo, Teams | Bỏ, trừ khi tổ chức có SMS gateway nội bộ |

---

## TS-22. Đa ngôn ngữ

Yêu cầu: NFR-07. MVP có tiếng Việt (mặc định) và tiếng Anh; kiến trúc cho phép thêm ngôn ngữ.

**Quy tắc chung**
- Code, comment, tên biến, dữ liệu test: **chỉ tiếng Anh**. Chữ hiển thị cho người dùng chỉ nằm trong file bản dịch.
- Nội dung do người dùng viết (bài, bình luận, tên community) không dịch.
- Ngôn ngữ của người dùng lưu ở `users.locale` (`vi`, `en`); dùng cho email, thông báo và lần đăng nhập sau (CT-012).

**Bản dịch dùng chung**
- File bản dịch nằm trong project `COne.Localization`: `src/COne.Localization/Resources/Strings.resx` (tiếng Anh, ngôn ngữ trung lập) và `Strings.vi.resx`. Web và desktop dùng chung, mỗi ngôn ngữ chỉ một file. Khóa đặt theo dạng `<Khu vực>_<Tên>`, ví dụ `Nav_Calendar`.
- `Languages`: danh sách ngôn ngữ hỗ trợ, mặc định tiếng Việt. `Translations.Get(key, culture)`: tra chuỗi.
- Test `COne.Localization.Tests` chặn thiếu bản dịch: mọi file `Strings.*.resx` phải có đúng bộ khóa của `Strings.resx` và không có giá trị rỗng.

**Web**
- Razor: `@T["Nav_Calendar"]` (`Translator` được inject sẵn trong `_Imports.razor`).
- Ngôn ngữ chọn theo thứ tự: cookie `.AspNetCore.Culture` → header `Accept-Language` → tiếng Việt.
- Đổi ngôn ngữ: `GET /culture/set?culture=en&redirectUri=/calendar` lưu cookie rồi tải lại trang. Chỉ cho chuyển hướng tới đường dẫn nội bộ, để tránh lỗi open redirect.

**App desktop**
- `Localization/Localizer`: tra chuỗi, đổi ngôn ngữ lúc đang chạy, đồng thời đặt `CurrentCulture` để ngày giờ và số hiển thị theo ngôn ngữ đã chọn.
- XAML: `Text="{l:Tr Nav_Calendar}"` (với `xmlns:l="using:COne.Desktop.Localization"`); chữ tự đổi khi đổi ngôn ngữ.
- ViewModel: đọc `Localizer[key]` và nghe sự kiện `CultureChanged` để làm mới chữ.
- Ngôn ngữ không hỗ trợ thì dùng tiếng Việt; khóa bị thiếu hiện `[Khóa]` để dễ phát hiện.

**Thêm một ngôn ngữ**
1. Tạo `src/COne.Localization/Resources/Strings.<mã>.resx` với đủ mọi khóa.
2. Thêm mã vào `Languages.Supported` và khóa `Language_<mã>` (tên ngôn ngữ viết bằng chính ngôn ngữ đó) vào mọi file.
3. Server: thêm mã vào danh sách ngôn ngữ hỗ trợ của Api (khi làm phần server, xem dưới).

**Server (làm khi có email/thông báo, CT-108)**
- Api dùng `RequestLocalization` theo header `Accept-Language` cho thông báo lỗi `ProblemDetails`.
- Email và thông báo dùng `users.locale` của người nhận, không theo người gửi.

## TS-23. Web app

Xem ADR-0005.

- Project `src/COne.Web`: Blazor Web App .NET 10, render **Interactive Server**, component **Radzen.Blazor**.
- Cấu trúc: `Components/App.razor` (khung HTML, theme Radzen), `Components/Routes.razor`, `Components/Layout/` (MainLayout, NavMenu, LanguagePicker), `Components/Pages/` (mỗi trang một file).
- **Quy tắc**
  - Dùng component Radzen (RadzenDataGrid, RadzenTemplateForm, RadzenDialog...) trước khi tự viết; chỉnh giao diện bằng class tiện ích `rz-*` và biến theme, hạn chế CSS riêng.
  - Component chỉ lo hiển thị; logic nghiệp vụ nằm ở Api. Gọi Api qua typed `HttpClient` và DTO trong `COne.Contracts` (CT-017).
  - Mọi chữ hiển thị qua `@T["Khoa"]`.
  - Mỗi component hay trang mới có test bUnit (`tests/COne.Web.Tests`); luồng HTTP (cookie, redirect) test bằng `WebApplicationFactory`.
- **Triển khai:** container `web` sau Caddy tại `/`. Chạy nhiều bản cần sticky session (`lb_policy cookie`) vì Interactive Server giữ một kết nối SignalR cho mỗi tab.
- **Hỗ trợ trình duyệt:** Chrome, Edge, Firefox, Safari bản mới; màn hình từ 768px (máy tính bảng) trở lên.

## TS-20. Câu hỏi mở kỹ thuật

1. Chọn thư viện editor rich text cho Avalonia (TS-8)?
2. ~~Tổ chức có AD/LDAP để Keycloak liên kết không?~~ Đã chốt: tài khoản riêng trong Keycloak, không dùng AD.
3. Người dùng ngoài mạng nội bộ truy cập qua VPN hay mở ra Internet (TS-5)?
4. Có CA nội bộ để cấp chứng chỉ TLS không?
5. Docker hay Podman cho Production; tổ chức có thuộc diện phải mua giấy phép Docker Desktop không?
6. Có SMTP nội bộ không?
7. Tổ chức có chứng thư code signing để ký bộ cài app desktop không?
8. Có cho phép đặt GitHub Actions self-hosted runner trong mạng nội bộ để deploy tự động không?
