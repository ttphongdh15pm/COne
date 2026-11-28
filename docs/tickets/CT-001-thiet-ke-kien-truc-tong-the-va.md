---
id: CT-001
title: "Thiết kế kiến trúc tổng thể và chốt tech stack"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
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
- [ ] Mọi thành phần server đều chạy được dưới dạng container, không phụ thuộc dịch vụ cloud
- [ ] Ước lượng cấu hình máy chủ (CPU, RAM, ổ đĩa) theo số người dùng dự kiến
- [ ] Được Tech Lead và PO duyệt

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
