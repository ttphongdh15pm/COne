---
id: CT-016
title: "Khung web app: layout Radzen, menu, đổi ngôn ngữ"
epic: EP-01
type: Story
priority: P0
points: 5
status: in-progress
depends_on: [CT-002]
urs: [NFR-05, NFR-07]
spec: [TS-23, TS-22, TS-5]
sprint: 2
---

# CT-016 · Khung web app: layout Radzen, menu, đổi ngôn ngữ

## Mô tả

Là người dùng, tôi muốn mở COne trên trình duyệt, thấy menu các mục chính và đổi được giữa tiếng Việt và tiếng Anh.

## Tiêu chí nghiệm thu

- [x] Project `COne.Web` (Blazor Web App, Interactive Server) dùng component Radzen
- [x] Layout có header, sidebar thu gọn được, menu: Bảng tin, Cộng đồng, Lịch, Tài liệu, Đã lưu, Cài đặt
- [x] Đổi ngôn ngữ ở header; cả trang đổi theo; lựa chọn được nhớ bằng cookie; mặc định tiếng Việt
- [x] Chuyển hướng sau khi đổi ngôn ngữ chỉ tới đường dẫn nội bộ (chặn open redirect)
- [x] Bản dịch dùng chung với app desktop (`COne.Localization`)
- [x] Container `web` trong compose, Caddy phục vụ ở `/`
- [x] Test bUnit cho menu, test HTTP cho đổi ngôn ngữ; test kiến trúc: web không tham chiếu Domain/Application/Infrastructure
- [ ] Hiển thị tốt trên Chrome, Edge, Firefox, Safari, màn hình từ 768px

## Ghi chú thực hiện

- 2026-11-28: Xong code, CI xanh ở `8e7be1a` (build, test, image `web` qua Trivy): `src/COne.Web`, `src/COne.Localization`, `tests/COne.Web.Tests`, `tests/COne.Localization.Tests`, service `web` trong `deploy/compose.yaml`, Caddy `handle` mặc định trỏ về `web`.
- Còn lại: kiểm tra tay trên các trình duyệt (MANUAL).

## Câu hỏi mở

_Không có._
