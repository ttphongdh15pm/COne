---
id: CT-009
title: "Bộ compose chạy được trên Docker và Podman"
epic: EP-00
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-001]
urs: [NFR-10]
spec: [TS-3, TS-4, TS-5]
sprint: 1
---

# CT-009 · Bộ compose chạy được trên Docker và Podman

## Mô tả

Đóng gói toàn bộ stack (proxy, api, worker, db, SeaweedFS, search, Keycloak, ClamAV, Gotenberg, giám sát) thành file compose dùng chung cho Docker và Podman.

## Tiêu chí nghiệm thu

- [x] `compose.yaml`, `compose.dev.yaml`, `compose.prod.yaml`, `.env.example` theo cấu trúc trong spec
- [ ] Một lệnh `up -d` dựng toàn bộ stack từ máy trống trên Docker Desktop (Windows, macOS) và Podman Desktop / Podman rootless (Linux)
- [ ] Mọi service có healthcheck; service phụ thuộc chờ service khác healthy
- [x] Chỉ reverse proxy mở cổng ra ngoài; mạng backend là `internal`
- [x] Image ghi phiên bản cố định, không dùng `latest`; image tự build chạy user không phải root
- [ ] Xử lý các điểm khác biệt Docker/Podman: cổng < 1024, nhãn SELinux `:Z`, tên image đầy đủ, tự khởi động khi bật máy (Quadlet / systemd)
- [ ] TLS bằng chứng chỉ CA nội bộ hoặc `tls internal` của Caddy
- [ ] README hướng dẫn cài đặt cho cả Docker và Podman

## Ghi chú thực hiện

Khung đã có trong `deploy/` (2026-11-28), đã qua `docker compose config -q` cho dev và prod. Còn lại: healthcheck cho `api`, `worker`, `auth`; chạy thử trên Podman rootless; cấu hình realm Keycloak; README hướng dẫn.

- 2026-11-28: `docker compose config -q` qua cho cả dev và prod; script tạo secret `scripts/init-secrets.sh` / `.ps1`.
- Còn lại: chưa `up` thử thật; healthcheck cho `api`, `worker`, `auth`; chạy thử Podman rootless; realm Keycloak; README cài đặt.
- 2026-11-28: CI build được image `api` và `worker` (user không phải root) và qua Trivy.

## Câu hỏi mở

_Không có._
