# ADR-0001: Tự host toàn bộ bằng container, không dùng cloud service

- **Trạng thái:** Accepted
- **Ngày:** 2026-11-28
- **Ticket:** CT-001

## Bối cảnh

Chủ dự án yêu cầu triển khai trên Docker Desktop hoặc Podman, không dùng cloud service (NFR-10).

## Quyết định

- Mọi thành phần server chạy bằng container, khai báo trong `deploy/compose*.yaml`
- Cùng một bộ file chạy được bằng `docker compose` và `podman compose`
- Chỉ dùng phần mềm mã nguồn mở hoặc giao thức chuẩn (S3, OIDC, SMTP, iCalendar)
- Mã nguồn và CI đặt trên GitHub; ứng dụng và dữ liệu chạy trong hạ tầng nội bộ

## Hệ quả

- Không thêm SDK hoặc package gọi dịch vụ cloud (Azure, AWS, Google, Firebase...). Thư viện client giao thức chuẩn như `AWSSDK.S3` được phép khi chỉ trỏ tới kho S3 nội bộ
- Tổ chức tự lo sao lưu, giám sát, vá lỗi (TS-14, TS-15)
- Production nên chạy Docker Engine hoặc Podman trên Linux; Docker Desktop cần giấy phép trả phí với tổ chức lớn
