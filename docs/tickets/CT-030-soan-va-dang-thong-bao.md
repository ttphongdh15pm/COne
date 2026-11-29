---
id: CT-030
title: "Soạn và đăng thông báo"
epic: EP-03
type: Story
priority: P0
points: 8
status: done
depends_on: [CT-021, CT-040, CT-005]
urs: [FR-20]
spec: [TS-8]
sprint: 3
---

# CT-030 · Soạn và đăng thông báo

## Mô tả

Là Moderator, tôi muốn đăng thông báo có tiêu đề, nội dung định dạng, ảnh bìa và file đính kèm.

## Tiêu chí nghiệm thu

- [x] Trường: tiêu đề (bắt buộc, ≤ 200 ký tự), nội dung rich text, ảnh bìa, tối đa 10 file đính kèm
- [x] Lưu nháp tự động mỗi 10 giây
- [x] Xem trước trước khi đăng
- [x] Sửa sau khi đăng hiển thị nhãn "Đã chỉnh sửa"
- [x] Bài mới xuất hiện realtime trên feed của thành viên

## Ghi chú thực hiện

**Chia nhỏ (người dùng đồng ý 2026-11-29)**: (1) server, (2) trang soạn bài và feed trên web, (3) realtime qua SignalR.

**Phần 1, server**

- `Post`: nội dung `BodyHtml` (HTML đã lọc, ADR-0006) và `BodyText` (chữ thuần), `CoverImageKey`, `EditedAt` ("Đã chỉnh sửa" khi sửa tiêu đề, nội dung, ảnh bìa hay file đính kèm sau khi đăng). Migration `PostHtmlBodyCoverAndEdits`.
- `PostService`: bài nháp chỉ tác giả thấy và sửa; đăng bài cần `CreatePost` trong kênh của bài (tính cờ "thành viên được đăng"); kênh đã lưu trữ không nhận bài mới và không đăng được (`409`); sửa/xóa bài người khác cần `EditAnyPost`/`DeleteAnyPost`; tối đa 10 file đính kèm.
- Api: `POST|GET /api/communities/{id}/channels/{channelId}/posts`, `GET /api/communities/{id}/posts` (feed cả community, ghim trước, mới trước, phân trang), `GET .../posts/drafts`, `GET|PUT|DELETE .../posts/{postId}`, `POST .../posts/{postId}/publish`,
  upload file đính kèm `.../posts/{postId}/attachments/uploads` (+ `complete`, `abort`, giữ tên file gốc), `DELETE .../attachments/{id}`, ảnh bìa `.../posts/{postId}/cover/uploads`, `DELETE .../cover`.
- Mức độ quan trọng và xác nhận đã đọc để CT-032/CT-033; ghim, hẹn giờ, hết hạn để CT-031.

**Phần 2, web**

- Trang soạn `/communities/{id}/posts/new` và `/communities/{id}/posts/{postId}/edit`: chọn kênh (chỉ kênh được đăng), tiêu đề, `RichTextEditor`, ảnh bìa, tối đa 10 file đính kèm (chọn nhiều file, upload thẳng lên kho; bài mới được lưu nháp trước khi đính file), xem trước (nội dung đã được Api lọc), lưu nháp, đăng.
- Tự lưu nháp mỗi 10 giây khi có thay đổi và đã có tiêu đề. Bài đã đăng chỉ lưu khi bấm "Lưu thay đổi" (người đọc không thấy bản sửa dở), và hiện nhãn "Đã chỉnh sửa".
- Trang community có feed thông báo (`PostFeed`, "Xem thêm" theo trang) và nút "Viết thông báo" cho người được đăng.

**Phần 3, realtime**: hub `/hubs/feed` trên Api; server web giữ kết nối SignalR theo phiên và cập nhật feed khi có bài mới, sửa hay xóa (xem TS-3).

**Package mới**: `Microsoft.AspNetCore.SignalR.Client` 10.0.15 (web nối tới hub của Api; test tích hợp).

**Test**: `PostTests` (Domain), `PostEndpointTests` (Integration: nháp riêng tư, đăng, quyền theo kênh, kênh lưu trữ, nhãn đã sửa, sửa/xóa bài người khác, tiêu đề, 10 file đính kèm, ảnh bìa), `FeedHubTests` (Integration: nhận sự kiện đăng/sửa/xóa, người ngoài không theo dõi được, cần đăng nhập), `PostPagesTests` (bUnit: tự lưu 10 giây, đăng, xem trước, đính file, giới hạn 10 file, bài đã đăng chỉ lưu khi bấm, feed, realtime). CI xanh ở run 46219998154.

**Kiểm tay với `compose up`**: upload file và ảnh bìa qua Caddy, feed tự cập nhật giữa hai trình duyệt.

## Câu hỏi mở

_Không có._
