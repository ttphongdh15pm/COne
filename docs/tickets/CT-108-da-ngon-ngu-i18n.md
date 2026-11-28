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
spec: [TS-22, TS-23]
sprint: 1
---

# CT-108 · Đa ngôn ngữ (i18n)

## Mô tả

MVP hỗ trợ tiếng Việt (mặc định) và tiếng Anh; kiến trúc cho phép thêm ngôn ngữ chỉ bằng file bản dịch.

## Tiêu chí nghiệm thu

- [x] Toàn bộ chuỗi giao diện nằm trong file ngôn ngữ, không hard-code; code và comment chỉ tiếng Anh
- [x] Đổi ngôn ngữ trong app desktop, chữ đổi ngay không cần khởi động lại
- [x] Đổi ngôn ngữ trên web, cả trang đổi theo, lựa chọn được nhớ (CT-016)
- [x] Một bộ bản dịch dùng chung cho web và desktop; thêm ngôn ngữ mới chỉ cần thêm file `Strings.<mã>.resx` và khai báo mã ngôn ngữ
- [x] Test chặn thiếu bản dịch (mọi file có đủ khóa, không rỗng)
- [x] Định dạng ngày giờ, số theo ngôn ngữ đã chọn
- [ ] Lưu ngôn ngữ đã chọn vào hồ sơ người dùng (`users.locale`), dùng lại ở lần mở app sau (cùng CT-012)
- [ ] Api trả thông báo lỗi theo `Accept-Language`
- [ ] Email và toast theo ngôn ngữ của người nhận

## Ghi chú thực hiện

- 2026-11-28: Phần app desktop xong, CI xanh ở `cc488b4`: `Localization/Localizer.cs`, `Localization/TrExtension.cs` (`{l:Tr Key}`), `Resources/Strings.resx` + `Strings.vi.resx`, ô chọn ngôn ngữ ở cửa sổ chính, test `LocalizationTests` và `MainWindowTests`. Thiết kế ghi ở TS-22.
- 2026-11-28: Bản dịch chuyển sang project dùng chung `COne.Localization` cho web và desktop (CI xanh ở `8e7be1a`).
- Còn lại: lưu lựa chọn vào hồ sơ (cần CT-010/CT-012), phía Api và email (làm khi có CT-080).

## Câu hỏi mở

_Không có._ (2026-11-28: người dùng đã duyệt câu chữ mới cho NFR-07, URS lên v1.2.)
