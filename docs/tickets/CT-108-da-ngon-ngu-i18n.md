---
id: CT-108
title: "Đa ngôn ngữ (i18n)"
epic: EP-11
type: NFR
priority: P0
points: 3
status: in-progress
depends_on: [CT-002]
urs: [NFR-07]
spec: [TS-22]
sprint: 1
---

# CT-108 · Đa ngôn ngữ (i18n)

## Mô tả

MVP hỗ trợ tiếng Việt (mặc định) và tiếng Anh; kiến trúc cho phép thêm ngôn ngữ chỉ bằng file bản dịch.

## Tiêu chí nghiệm thu

- [ ] Toàn bộ chuỗi giao diện nằm trong file ngôn ngữ, không hard-code; code và comment chỉ tiếng Anh
- [ ] Đổi ngôn ngữ trong app, chữ đổi ngay không cần khởi động lại
- [ ] Thêm ngôn ngữ mới chỉ cần thêm file `Strings.<mã>.resx` và khai báo mã ngôn ngữ
- [ ] Test chặn thiếu bản dịch (mọi file có đủ khóa, không rỗng)
- [ ] Định dạng ngày giờ, số theo ngôn ngữ đã chọn
- [ ] Lưu ngôn ngữ đã chọn vào hồ sơ người dùng (`users.locale`), dùng lại ở lần mở app sau (cùng CT-012)
- [ ] Api trả thông báo lỗi theo `Accept-Language`
- [ ] Email và toast theo ngôn ngữ của người nhận

## Ghi chú thực hiện

- 2026-11-28: Đã viết phần app desktop (chờ CI xác nhận): `Localization/Localizer.cs`, `Localization/TrExtension.cs` (`{l:Tr Key}`), `Resources/Strings.resx` + `Strings.vi.resx`, ô chọn ngôn ngữ ở cửa sổ chính, test `LocalizationTests` và `MainWindowTests`. Thiết kế ghi ở TS-22.
- Còn lại: lưu lựa chọn vào hồ sơ (cần CT-010/CT-012), phía Api và email (làm khi có CT-080).

## Câu hỏi mở

- Người dùng yêu cầu (2026-11-28) mở rộng NFR-07 thành: hỗ trợ nhiều ngôn ngữ, MVP có tiếng Việt và tiếng Anh, đổi ngôn ngữ ngay trong app. `docs/URS.md` chỉ người dùng sửa; đề xuất câu chữ mới cho NFR-07 nằm trong câu trả lời gửi người dùng.
