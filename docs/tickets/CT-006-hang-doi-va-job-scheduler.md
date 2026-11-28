---
id: CT-006
title: "Hàng đợi và job scheduler"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-003]
urs: [NFR-03, FR-21, FR-43]
spec: [TS-10]
sprint: 1
---

# CT-006 · Hàng đợi và job scheduler

## Mô tả

Hạ tầng chạy job hẹn giờ (đăng bài, nhắc lịch) và gửi hàng loạt.

## Tiêu chí nghiệm thu

- [ ] Dùng Hangfire với kho PostgreSQL (không cần RabbitMQ cho MVP)
- [ ] Job hẹn giờ chạy đúng thời điểm, sai lệch ≤ 1 phút
- [ ] Retry có backoff (ví dụ 3 lần: 1, 5, 15 phút), sau đó chuyển Failed và cảnh báo
- [ ] Job idempotent: chạy lại không gửi trùng cho cùng một người
- [ ] Dashboard Hangfire xem job đang chờ, lỗi, đã chạy, chỉ Admin truy cập
- [ ] Chạy nhiều instance worker không bị xử lý trùng

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
