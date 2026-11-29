---
id: CT-042
title: "Định dạng cơ bản trong bình luận"
epic: EP-04
type: Story
priority: P1
points: 3
status: done
depends_on: [CT-040]
urs: [FR-53]
spec: []
sprint: 7
---

# CT-042 · Định dạng cơ bản trong bình luận

## Tiêu chí nghiệm thu

- [x] Bình luận hỗ trợ đậm, nghiêng, link, code inline, emoji
- [x] Không cho tiêu đề, bảng, màu chữ trong bình luận
- [x] Link tự nhận diện và hiển thị preview tiêu đề trang (nếu lấy được)

## Ghi chú thực hiện

- CT-040 còn `in-progress` chỉ vì kiểm tay phím tắt; hồ sơ `Comment` đã có từ CT-040.
- **Định dạng**: hồ sơ `Comment` giữ đậm, nghiêng, link, code inline; bỏ tiêu đề, bảng, màu chữ, gạch chân (test `Comment_profile_keeps_only_bold_italic_links_and_inline_code`). Thanh công cụ bình luận chỉ có đậm, nghiêng, link, code inline và emoji (CT-041).
- **Tự nhận diện link**: khi lưu bình luận, server biến `https://...`, `http://...`, `www....` trong chữ thành link (`rel="noopener noreferrer nofollow"`, mở tab mới); bỏ dấu câu ở cuối, giữ ngoặc đóng nếu link có ngoặc mở; không đụng `<code>` và link có sẵn. Bài thông báo (hồ sơ Full) không đổi.
- **Preview tiêu đề**: người dùng chốt (2026-11-29) **Internet + tên miền nội bộ được admin cho phép**. `LinkPreviewer` (Infrastructure) chặn SSRF: chỉ http/https cổng 80/443, không user:pass; kiểm địa chỉ đích sau DNS cho mọi kết nối (kể cả chuyển hướng, chống DNS rebinding); địa chỉ nội bộ chỉ cho `LinkPreview:InternalHosts`; loopback/link-local/multicast luôn chặn; 5 giây, 256 KB, 3 lần chuyển hướng; không dùng proxy; cache trong bộ nhớ. Endpoint `POST /api/content/link-previews` (≤ 5 link, 30 lần/phút/người).
- **Web**: `RichTextView ShowLinkPreviews="true"` hiện thẻ tiêu đề + tên miền cho tối đa 3 link có tiêu đề. Màn hình bình luận chưa có (CT-070) nên CT-070 sẽ dùng component này.
- Cấu hình: `LINK_PREVIEW_INTERNAL_HOSTS` trong `deploy/.env` (xem `docs/runbook.md` mục 3).
- File chính: `Infrastructure/Content/{HtmlRichText,LinkPreviewer,LinkPreviewOptions}.cs`, `Application/Content/ILinkPreviewer.cs`, `Api/Endpoints/ContentEndpoints.cs`, `Api/Program.cs` (rate limiter), `Contracts/Content/LinkPreviewContracts.cs`, `Web/Components/RichText/{LinkPreviews.razor,LinkFinder.cs,RichTextView.razor}`, `deploy/compose.yaml`, `deploy/.env.example`.
- Test: `HtmlRichTextTests`, `LinkPreviewerTests` (không mạng), `LinkPreviewEndpointTests` (Api, preview giả), `LinkPreviewsTests` (bUnit).
- Kiểm tay còn lại: lấy tiêu đề một trang Internet thật và một trang nội bộ trong danh sách khi chạy `compose up`.

## Câu hỏi mở

_Không có._
