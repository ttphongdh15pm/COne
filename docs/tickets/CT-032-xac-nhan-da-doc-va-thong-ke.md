---
id: CT-032
title: "Xác nhận đã đọc và thống kê người xem"
epic: EP-03
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-030]
urs: [FR-23]
spec: []
sprint: 4
---

# CT-032 · Xác nhận đã đọc và thống kê người xem

## Tiêu chí nghiệm thu

- [x] Người đăng bật tùy chọn "Yêu cầu xác nhận đã đọc"
- [x] Thành viên thấy nút "Đã đọc"; bấm xong không bấm lại được
- [x] Người đăng xem: số đã xem, số đã xác nhận, danh sách chưa xác nhận
- [x] Gửi nhắc lại cho người chưa xác nhận (giới hạn 1 lần / 24h)
- [x] Xuất danh sách ra CSV

## Ghi chú thực hiện

- **Xem**: mỗi lần feed hoặc trang bài trả bài đã đăng, Api ghi `post_reads.viewed_at` (lần đầu, `ON CONFLICT DO NOTHING`); bài của chính mình không tính.
- **Xác nhận**: `POST .../posts/{id}/confirm` (quyền `ConfirmRead`). Bấm lại không đổi gì (200); bài không bật tùy chọn trả 409. Tùy chọn bật khi tạo hoặc khi sửa (`RequiresReadConfirmation`).
- **Thống kê**: `GET .../posts/{id}/reads` cho người đăng hoặc người có `ViewReadStatsAny`; người khác 403. "Số người cần đọc" = thành viên đang hoạt động trừ người đăng.
- **Nhắc**: `POST .../posts/{id}/remind` tạo thông báo trong app (`post.read.reminder`) cho người chưa xác nhận; lần nhắc lưu ở `posts.read_reminder_sent_at`; trong 24 giờ trả 409 kèm `nextReminderAt`.
- **CSV**: `GET .../posts/{id}/reads.csv`, UTF-8 có BOM (Excel đọc được tiếng Việt), giờ UTC ISO 8601, chống chèn công thức (giá trị bắt đầu bằng `= + - @` thêm `'`).
- **Web**: ô "Yêu cầu xác nhận đã đọc" trong trình soạn; nút "Đã đọc"/nhãn đã xác nhận trên thẻ bài; trang `/communities/{cid}/posts/{pid}/reads` với số liệu, danh sách chưa xác nhận, nút nhắc và xuất CSV.
- Migration: `AddPostReadReminder`.
- File chính: `Domain/Posts/Post.cs`, `Application/Posts/ReadService.cs`, `Infrastructure/Persistence/Repositories/PostReadRepository.cs`, `Api/Endpoints/{PostEndpoints,ReadStatsCsv}.cs`, `Web/Components/Pages/Posts/PostReads.razor`, `Web/Components/Posts/{PostCard,PostFeed}.razor`, `wwwroot/js/cone-download.js`.
- Test: `PostTests` (domain), `PostReadTests` (Api), `PostPagesTests` (bUnit).
- Thông báo nhắc hiện chỉ lưu trong bảng `notifications`; hiển thị chuông thông báo thuộc ticket thông báo trong app.

## Câu hỏi mở

_Không có._
