# ADR-0006: Soạn nội dung kiểu Word, lưu HTML đã lọc

- **Trạng thái:** Accepted
- **Ngày:** 2026-11-29
- **Ticket:** CT-040 (dùng cho CT-030, CT-042, mô tả sự kiện)

## Bối cảnh

TS-8 để ngỏ việc lưu nội dung bài viết dạng Markdown mở rộng hay HTML đã lọc, chốt ở CT-040. Web làm trước (ADR-0005),
người soạn thông báo phần lớn không quen Markdown, và FR-25 cần màu chữ, highlight, gạch chân, bảng: những thứ Markdown chuẩn không có.

## Các phương án

| Phương án | Ưu điểm | Nhược điểm |
| --- | --- | --- |
| **Soạn kiểu Word (RadzenHtmlEditor), lưu HTML đã lọc** | Đúng thứ người dùng thấy; giữ đủ định dạng FR-25; ít chuyển đổi | App desktop cần thư viện hiển thị/soạn HTML |
| Soạn kiểu Word, lưu Markdown | Nguồn gọn, dễ đọc | Phải đổi HTML ↔ Markdown mỗi lần soạn; màu chữ, gạch chân cần cú pháp riêng; dễ mất định dạng |
| Soạn Markdown có thanh công cụ | Desktop dễ làm | Người dùng thấy ký hiệu `**`, `#`; kém thân thiện |

## Quyết định

Người dùng chọn phương án 1 (2026-11-29). Nội dung lưu là **HTML đã lọc theo whitelist** ở server (thư viện HtmlSanitizer):

- Bài viết, mô tả sự kiện (hồ sơ `Full`): đoạn văn, đậm, nghiêng, gạch chân, gạch ngang, màu chữ và nền (chỉ `color`, `background-color`), `mark`,
  H1–H3, danh sách, bảng, trích dẫn, khối code, code inline, link `http`/`https`/`mailto`.
- Bình luận (hồ sơ `Comment`): đậm, nghiêng, link, code inline.
- Link luôn có `rel="noopener noreferrer nofollow"` và mở tab mới. Mọi thứ khác bị bỏ (script, iframe, `on*`, `javascript:`, class, style lạ từ Word).
- Server lọc mỗi khi lưu, và lọc cả nội dung dán vào editor (Api `POST /api/content/clean`), nên editor, màn hình xem và email dùng cùng một HTML.
- Bản chữ thuần (không thẻ) sinh từ HTML cho tìm kiếm, xem trước và email dạng text.

## Hệ quả

- Cột nội dung bài viết đổi từ `body_markdown` sang `body_html` (CT-030).
- TS-8 cập nhật theo quyết định này; tiêu chí "lưu Markdown" của CT-040 đổi tương ứng.
- App desktop (sprint 9) cần chọn thư viện hiển thị HTML cho Avalonia và editor tương thích; ghi trong ADR riêng khi làm.
