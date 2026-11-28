---
id: CT-001
title: "Thiết kế kiến trúc tổng thể và chốt tech stack"
epic: EP-00
type: Tech
priority: P0
points: 5
status: in-progress
depends_on: [CT-101]
urs: [NFR-01..09]
spec: [TS-2, TS-3, TS-20]
sprint: null
---

# CT-001 · Thiết kế kiến trúc tổng thể và chốt tech stack

## Mô tả

Xây dựng tài liệu kiến trúc: các service, luồng dữ liệu, lựa chọn CSDL, storage, queue, search, thông báo realtime, môi trường triển khai.

## Tiêu chí nghiệm thu

- [ ] Có sơ đồ kiến trúc (C4 mức Context + Container)
- [ ] Có ADR (Architecture Decision Record) cho: CSDL, job/hàng đợi, search, kho file S3, Docker hay Podman, thư viện editor desktop
- [x] Mọi thành phần server đều chạy được dưới dạng container, không phụ thuộc dịch vụ cloud
- [ ] Ước lượng cấu hình máy chủ (CPU, RAM, ổ đĩa) theo số người dùng dự kiến
- [ ] Được Tech Lead và PO duyệt

## Ghi chú thực hiện

- 2026-11-28: Có sơ đồ kiến trúc dạng Mermaid ở TS-2 (chưa theo chuẩn C4) và ADR-0001 (tự host), ADR-0002 (.NET 10 + Avalonia), ADR-0003 (SeaweedFS), ADR-0004 (Hangfire). Còn thiếu: ADR cho search và editor desktop, ước lượng cấu hình máy chủ theo số người dùng thật (chờ CT-101), duyệt của Tech Lead và PO.

## Câu hỏi mở

_Không có._
