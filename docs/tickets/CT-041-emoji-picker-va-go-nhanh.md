---
id: CT-041
title: "Emoji picker và gõ nhanh"
epic: EP-04
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-040]
urs: [FR-52]
spec: [TS-8]
sprint: 3
---

# CT-041 · Emoji picker và gõ nhanh

## Tiêu chí nghiệm thu

- [x] Bảng chọn emoji có phân nhóm, tìm kiếm (tiếng Việt và tiếng Anh), mục "Dùng gần đây"
- [x] Gõ `:` + tên (ví dụ `:smile:`) hiện gợi ý autocomplete
- [x] Hỗ trợ màu da (skin tone)
- [x] Emoji lưu dạng Unicode; CSDL dùng UTF-8 đầy đủ
- [x] Bộ ảnh emoji đóng gói sẵn trong app, không tải từ CDN ngoài; hiển thị đồng nhất giữa các nền tảng

## Ghi chú thực hiện

- CT-040 còn `in-progress` chỉ vì phần kiểm tay phím tắt; editor đã chạy nên làm tiếp CT-041.
- **Dữ liệu**: `emojibase-data` 18.0.0 (MIT) → `wwwroot/emoji/emoji-data.json` (~300 KB, 1923 emoji, tên tiếng Anh + tiếng Việt, từ khóa, shortcode GitHub/emojibase, 5 màu da). Sinh lại bằng `scripts/emoji/build-emoji-assets.py`. Chỉ tải khi mở bảng chọn hoặc gõ `:`.
- **Font**: Noto Color Emoji (OFL) từ `@fontsource/noto-color-emoji` 5.3.2, chỉ giữ woff2, chia theo `unicode-range`; thêm vào cuối `--rz-text-font-family` để emoji giống nhau trên Windows/macOS/Linux mà chữ thường không đổi. Ghi giấy phép ở `THIRD-PARTY-NOTICES.md`.
- **Bảng chọn** (nút mặt cười trên thanh công cụ, có ở cả hồ sơ Full và Comment): ô tìm (tiếng Việt có/không dấu, tiếng Anh, shortcode), chọn màu da, mục "Dùng gần đây" (24 emoji), 9 nhóm. Esc hoặc bấm ra ngoài để đóng.
- **Gõ nhanh**: `:smi` hiện gợi ý ngay dưới con trỏ (mũi tên lên/xuống, Enter/Tab chọn, Esc bỏ); gõ trọn `:smile:` thì thay ngay.
- "Dùng gần đây" và màu da lưu `localStorage` theo trình duyệt (không đồng bộ giữa máy). Nếu cần đồng bộ theo tài khoản thì làm ticket riêng.
- **Unicode/UTF-8**: emoji chèn dạng văn bản Unicode; test bộ lọc HTML giữ nguyên emoji (cả màu da, ZWJ, cờ); test CSDL kiểm encoding `UTF8` và lưu đúng emoji. Compose ghi rõ `POSTGRES_INITDB_ARGS: --encoding=UTF8` (chỉ áp dụng khi tạo volume mới).
- **CI**: thêm bước `node --test tests/js/*.test.js` cho logic thuần (`cone-emoji-core.js`).
- File chính: `wwwroot/js/cone-emoji{,-core}.js`, `wwwroot/emoji/`, `wwwroot/fonts/noto-color-emoji/`, `Components/RichText/RichTextEditor.razor`, `Components/App.razor`, `wwwroot/app.css`, `scripts/emoji/build-emoji-assets.py`, `deploy/compose.yaml`, `.github/workflows/ci.yml`.
- Test: `tests/js/emoji-core.test.js`, `RichTextEditorTests` (bUnit), `HtmlRichTextTests`, `MigrationTests`.
- **Kiểm tay còn lại** (bUnit không chạy được JS trong trình duyệt): mở bảng chọn, chèn đúng vị trí con trỏ, gợi ý `:smi`, đổi màu da, "Dùng gần đây" sau khi tải lại trang, hiển thị trên Windows và macOS.

## Câu hỏi mở

_Không có._
