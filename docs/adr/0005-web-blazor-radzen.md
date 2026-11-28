# ADR-0005: Bản web dùng Blazor + Radzen, làm trước app desktop

- **Trạng thái:** Accepted (Blazor + Radzen, ưu tiên web: người dùng chốt ngày 2026-11-28). Chế độ render Interactive Server: Proposed
- **Ngày:** 2026-11-28
- **Ticket:** CT-016, CT-017

## Bối cảnh

Người dùng bổ sung yêu cầu có bản web, viết bằng Blazor và bộ component Radzen, và làm **web trước, desktop sau** (NFR-05). ADR-0002 (Avalonia cho desktop) vẫn giữ, nhưng desktop chuyển xuống ưu tiên 2.

## Các phương án chế độ render

| Phương án | Ưu điểm | Nhược điểm |
| --- | --- | --- |
| **Interactive Server** | Trang mở nhanh, không tải .NET xuống trình duyệt; code chạy trên server nên dễ bảo mật; hợp với mạng nội bộ | Mỗi tab giữ một kết nối SignalR; mất mạng thì phải kết nối lại; chạy nhiều bản cần sticky session |
| Interactive WebAssembly | Chạy được khi mạng chập chờn; server nhẹ hơn | Lần đầu tải nặng; code ở trình duyệt, phải chặn kỹ ở Api |
| Interactive Auto | Kết hợp cả hai | Phức tạp hơn, hai nơi chạy code |

## Quyết định

- Project `COne.Web` (Blazor Web App, .NET 10), render **Interactive Server** cho toàn app ở MVP.
- Component giao diện dùng **Radzen.Blazor** (MIT, miễn phí, mã nguồn mở).
- Web nói chuyện với `COne.Api` qua HTTP và DTO trong `COne.Contracts`, giống app desktop; không tham chiếu Domain, Application hay Infrastructure (có test kiến trúc kiểm tra).
- Bản dịch dùng chung project `COne.Localization` cho web và desktop.
- Caddy phục vụ web ở `/`; Api vẫn ở `/api`, `/hubs`.

## Hệ quả

- Đăng nhập web theo mô hình BFF: `COne.Web` dùng OIDC với Keycloak, giữ token phía server, gắn token khi gọi Api (CT-017).
- Chạy nhiều bản `web` cần sticky session ở Caddy (`lb_policy cookie`).
- Thông báo realtime: web nhận qua SignalR của Api; thông báo của trình duyệt (Notification API) làm ở CT-081.
- Có thể chuyển trang nào cần chạy được khi mạng yếu sang WebAssembly sau mà không đổi Api.
