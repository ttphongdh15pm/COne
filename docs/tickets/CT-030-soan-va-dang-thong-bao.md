---
id: CT-030
title: "Soạn và đăng thông báo"
epic: EP-03
type: Story
priority: P0
points: 8
status: in-progress
depends_on: [CT-021, CT-040, CT-005]
urs: [FR-20]
spec: [TS-8]
sprint: 3
---

# CT-030 · Soạn và đăng thông báo

## Mô tả

Là Moderator, tôi muốn đăng thông báo có tiêu đề, nội dung định dạng, ảnh bìa và file đính kèm.

## Tiêu chí nghiệm thu

- [ ] Trường: tiêu đề (bắt buộc, ≤ 200 ký tự), nội dung rich text, ảnh bìa, tối đa 10 file đính kèm
- [ ] Lưu nháp tự động mỗi 10 giây
- [ ] Xem trước trước khi đăng
- [ ] Sửa sau khi đăng hiển thị nhãn "Đã chỉnh sửa"
- [ ] Bài mới xuất hiện realtime trên feed của thành viên

## Ghi chú thực hiện

**Chia nhỏ (người dùng đồng ý 2026-11-29)**: (1) server, (2) trang soạn bài và feed trên web, (3) realtime qua SignalR.

**Phần 1, server**

- `Post`: nội dung `BodyHtml` (HTML đã lọc, ADR-0006) và `BodyText` (chữ thuần), `CoverImageKey`, `EditedAt` ("Đã chỉnh sửa" khi sửa tiêu đề, nội dung, ảnh bìa hay file đính kèm sau khi đăng). Migration `PostHtmlBodyCoverAndEdits`.
- `PostService`: bài nháp chỉ tác giả thấy và sửa; đăng bài cần `CreatePost` trong kênh của bài (tính cờ "thành viên được đăng"); kênh đã lưu trữ không nhận bài mới và không đăng được (`409`); sửa/xóa bài người khác cần `EditAnyPost`/`DeleteAnyPost`; tối đa 10 file đính kèm.
- Api: `POST|GET /api/communities/{id}/channels/{channelId}/posts`, `GET /api/communities/{id}/posts` (feed cả community, ghim trước, mới trước, phân trang), `GET .../posts/drafts`, `GET|PUT|DELETE .../posts/{postId}`, `POST .../posts/{postId}/publish`,
  upload file đính kèm `.../posts/{postId}/attachments/uploads` (+ `complete`, `abort`, giữ tên file gốc), `DELETE .../attachments/{id}`, ảnh bìa `.../posts/{postId}/cover/uploads`, `DELETE .../cover`.
- Mức độ quan trọng và xác nhận đã đọc để CT-032/CT-033; ghim, hẹn giờ, hết hạn để CT-031.

## Câu hỏi mở

_Không có._
