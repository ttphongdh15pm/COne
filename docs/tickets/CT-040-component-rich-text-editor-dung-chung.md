---
id: CT-040
title: "Component rich text editor dùng chung"
epic: EP-04
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-002]
urs: [FR-25]
spec: [TS-8]
sprint: 3
---

# CT-040 · Component rich text editor dùng chung

## Mô tả

Một editor dùng cho thông báo, mô tả sự kiện và bình luận, cấu hình được bộ công cụ.

## Tiêu chí nghiệm thu

- [x] Hỗ trợ: đậm, nghiêng, gạch chân, gạch ngang, màu chữ, highlight, tiêu đề H1–H3, danh sách có/không thứ tự, bảng, trích dẫn, khối code, link
- [ ] Phím tắt chuẩn (Ctrl/Cmd + B, I, U, K) và cú pháp Markdown nhanh (`**`, `#`, `-`)
- [x] Dán từ Word/trình duyệt giữ định dạng cơ bản, loại bỏ style lạ
- [x] Lưu nội dung dạng HTML đã lọc theo whitelist (ADR-0006, người dùng chọn 2026-11-29 thay cho Markdown); server sinh bản chữ thuần
- [x] Sanitize phía server chống XSS (whitelist thẻ và thuộc tính)
- [ ] Hiển thị giống nhau giữa editor, màn hình xem và email

## Ghi chú kỹ thuật

xem TS-8.

## Ghi chú thực hiện

**Quyết định (2026-11-29)**: người dùng chọn soạn kiểu Word, lưu HTML đã lọc (ADR-0006). TS-8 đã cập nhật.

- Server: port `IRichText` (Application), `HtmlRichText` (Infrastructure, HtmlSanitizer 11.0.26) với hai hồ sơ `Full` và `Comment`; bản chữ thuần cho tìm kiếm/xem trước; endpoint `POST /api/content/clean` để lọc nội dung dán vào.
- Web: `RichTextEditor` (bọc `RadzenHtmlEditor`, bộ công cụ theo hồ sơ, nút trích dẫn/khối code/code inline), `RichTextView` (hiển thị HTML đã lọc), CSS chung `.cone-rich-text` cho vùng soạn và vùng xem, module `wwwroot/js/cone-editor.js` (Ctrl/Cmd+K, gõ nhanh kiểu Markdown).
- Ctrl/Cmd + B, I, U do trình duyệt xử lý sẵn trong vùng soạn.

**File chính**: `docs/adr/0006-noi-dung-html-da-loc.md`, `src/COne.Application/Content/IRichText.cs`, `src/COne.Infrastructure/Content/HtmlRichText.cs`, `src/COne.Api/Endpoints/ContentEndpoints.cs`,
`src/COne.Contracts/Content/ContentContracts.cs`, `src/COne.Web/Components/RichText/*`, `src/COne.Web/wwwroot/js/cone-editor.js`, `src/COne.Web/wwwroot/app.css`.

**Test**: `HtmlRichTextTests` (XSS, link nguy hiểm, giữ đủ bộ công cụ FR-25, dọn markup Word, hồ sơ bình luận, nội dung rỗng, chữ thuần, emoji), `ContentEndpointTests` (Integration), `RichTextEditorTests` (bUnit). CI xanh ở run 46211350029.

**Còn lại (kiểm tay trên trình duyệt):** phím tắt và gõ nhanh kiểu Markdown chạy bằng JavaScript nên bUnit không kiểm được; email dùng cùng HTML sẽ kiểm khi làm email (CT-08x).

## Câu hỏi mở

_Không có._
