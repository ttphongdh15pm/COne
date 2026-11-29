---
id: CT-006
title: "Hàng đợi và job scheduler"
epic: EP-00
type: Tech
priority: P0
points: 5
status: done
depends_on: [CT-003]
urs: [NFR-03, FR-21, FR-43]
spec: [TS-10]
sprint: 1
---

# CT-006 · Hàng đợi và job scheduler

## Mô tả

Hạ tầng chạy job hẹn giờ (đăng bài, nhắc lịch) và gửi hàng loạt.

## Tiêu chí nghiệm thu

- [x] Dùng Hangfire với kho PostgreSQL (không cần RabbitMQ cho MVP)
- [x] Job hẹn giờ chạy đúng thời điểm, sai lệch ≤ 1 phút
- [x] Retry có backoff (ví dụ 3 lần: 1, 5, 15 phút), sau đó chuyển Failed và cảnh báo
- [x] Job idempotent: chạy lại không gửi trùng cho cùng một người
- [x] Dashboard Hangfire xem job đang chờ, lỗi, đã chạy, chỉ Admin truy cập
- [x] Chạy nhiều instance worker không bị xử lý trùng

## Ghi chú thực hiện

**Thiết kế (2026-11-29)**: xem TS-10 mục "Hiện thực (CT-006)".

- Package: `Hangfire.Core`, `Hangfire.NetCore`, `Hangfire.AspNetCore` 1.8.23, `Hangfire.PostgreSql` 1.20.12; ghim `Newtonsoft.Json` 13.0.4 vì Hangfire.Core cho phép bản cũ có lỗ hổng đã công bố.
- Worker: server Hangfire (bỏ `HeartbeatService`), đăng ký job định kỳ `cleanup-idempotency-keys` (02:00 UTC hằng ngày).
- Api: `AddConeJobs(prepareSchema: false)` và dashboard `/ops/jobs` (OIDC + cookie riêng, policy chỉ Admin).
- Bảng mới `job_idempotency_keys` (migration `AddJobIdempotencyKeys`).
- Hạ tầng: Caddy chuyển `/ops/*` sang Api; Keycloak `cone-web` thêm redirect `/ops/signin-oidc`; Api nhận `Operations__ClientSecret`.

**File chính**: `src/COne.Application/Jobs/*`, `src/COne.Infrastructure/Jobs/*`, `src/COne.Api/Jobs/JobsDashboard.cs`, `src/COne.Worker/*`,
`deploy/compose.yaml`, `deploy/Caddyfile`, `deploy/keycloak/import/cone-realm.json`, TS-10, ADR-0004 (Accepted), `docs/runbook.md`.

**Kiểm tra**: CI xanh ở run 46208749841. Kiểm tay còn lại với `compose up`: mở `/ops/jobs` bằng tài khoản `cone-admin` (và tài khoản thường bị chặn).

**Test**: `BackgroundJobTests` (Integration, PostgreSQL thật: hai server chạy 40 job mỗi job đúng một lần; job hẹn giờ chạy đúng giờ; chính sách retry; job lỗi hẳn ghi cảnh báo; `RunOnceAsync` không làm trùng và trả khóa khi lỗi; dọn khóa cũ), `JobsDashboardTests` (chưa đăng nhập thì chuyển sang Keycloak, bearer token không mở được, chỉ Admin qua policy, vai trò đọc từ access token).

## Câu hỏi mở

- Kênh cảnh báo khi job Failed hiện là log mức Error (EventId 6001); gửi email/thông báo cho Admin làm cùng hệ thống giám sát (TS-14) hoặc thông báo (CT-08x).
