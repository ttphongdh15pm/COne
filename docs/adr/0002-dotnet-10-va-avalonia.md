# ADR-0002: Backend .NET 10, client desktop Avalonia

- **Trạng thái:** Accepted. Thứ tự ưu tiên client đổi theo ADR-0005: làm web trước, desktop sau
- **Ngày:** 2026-11-28
- **Ticket:** CT-001

## Bối cảnh

Chủ dự án chọn backend .NET 10 và ưu tiên client desktop viết bằng C#. Repo được phát triển chủ yếu bằng AI (Claude Code), nên cần công nghệ có test tự động được cả phần giao diện.

## Các phương án client

| Phương án | Ưu điểm | Nhược điểm |
| --- | --- | --- |
| WPF | Nhiều tài liệu, ổn định | Chỉ Windows; test UI tự động khó |
| WinUI 3 | Giao diện Windows hiện đại | Chỉ Windows; đóng gói phức tạp; test UI khó |
| .NET MAUI | Có thể dùng chung cho mobile sau này | Desktop chưa mạnh bằng các phương án khác |
| **Avalonia UI 11** | Chạy Windows, macOS, Linux; test headless chạy được trong CI | Ít tài liệu hơn WPF |

## Quyết định

- Backend: ASP.NET Core trên .NET 10 (LTS), EF Core + PostgreSQL
- Client: Avalonia UI 11 + CommunityToolkit.Mvvm, MVVM với compiled binding
- Kiến trúc phân lớp Domain / Application / Infrastructure / Api, có test kiến trúc kiểm tra tự động

## Hệ quả

- Test giao diện dùng `Avalonia.Headless.XUnit`, chạy được trong CI không cần màn hình
- Chuyển sang WPF sau này: giữ ViewModel, viết lại View
