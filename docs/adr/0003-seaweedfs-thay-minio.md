# ADR-0003: Kho file dùng SeaweedFS qua API S3, không dùng MinIO

- **Trạng thái:** Proposed
- **Ngày:** 2026-11-28
- **Ticket:** CT-005

## Bối cảnh

Spec ban đầu chọn MinIO. MinIO đã ngừng phát hành image Docker bản community từ 10/2025, chuyển sang chế độ bảo trì (12/2025) và bị archive repo (2/2026).

## Các phương án

| Phương án | Ưu điểm | Nhược điểm |
| --- | --- | --- |
| MinIO (tự build hoặc bản fork) | Quen thuộc, nhiều tài liệu | Không còn được bảo trì chính thức |
| **SeaweedFS** | Apache 2.0, có image chính thức, hỗ trợ API S3 | Cấu hình phức tạp hơn khi chạy phân tán |
| Garage | Nhẹ, dễ vận hành | Ít tính năng S3 hơn |

## Quyết định

Dùng SeaweedFS (`server -s3`). Code chỉ phụ thuộc API S3 qua một interface trong Application, nên đổi kho không phải sửa code nghiệp vụ.

## Hệ quả

- Test tích hợp chạy SeaweedFS bằng Testcontainers
- Cần xác nhận lại khi thực hiện CT-005
