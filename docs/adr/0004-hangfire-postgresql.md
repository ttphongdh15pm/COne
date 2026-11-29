# ADR-0004: Job hẹn giờ và hàng đợi dùng Hangfire với PostgreSQL

- **Trạng thái:** Accepted (2026-11-29, CT-006)
- **Ngày:** 2026-11-28
- **Ticket:** CT-006

## Bối cảnh

Cần job hẹn giờ (đăng bài, nhắc lịch) và gửi hàng loạt (NFR-03), muốn ít container nhất có thể.

## Các phương án

| Phương án | Ưu điểm | Nhược điểm |
| --- | --- | --- |
| **Hangfire + PostgreSQL** | Không thêm container; có dashboard; retry sẵn | Thông lượng thấp hơn broker chuyên dụng |
| Quartz.NET + RabbitMQ | Mạnh, linh hoạt | Thêm container, phức tạp hơn |

## Quyết định

Dùng Hangfire, lưu job trong PostgreSQL, chạy server Hangfire trong `COne.Worker`. Xem lại nếu kiểm thử tải (CT-107) không đạt.

## Hệ quả

- Dashboard Hangfire chỉ cho Admin, đặt sau reverse proxy
- Job phải idempotent (TS-10)
