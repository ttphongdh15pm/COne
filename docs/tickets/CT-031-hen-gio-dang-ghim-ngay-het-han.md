---
id: CT-031
title: "Hẹn giờ đăng, ghim, ngày hết hạn"
epic: EP-03
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-030, CT-006]
urs: [FR-21]
spec: [TS-3, TS-10]
sprint: 4
---

# CT-031 · Hẹn giờ đăng, ghim, ngày hết hạn

## Tiêu chí nghiệm thu

- [x] Chọn ngày giờ đăng trong tương lai; bài ở trạng thái "Đã lên lịch"
- [x] Sửa hoặc hủy bài đã lên lịch trước giờ đăng
- [x] Ghim tối đa 3 bài mỗi kênh, bài ghim luôn ở đầu
- [x] Đến ngày hết hạn, bài tự ẩn khỏi feed nhưng vẫn tìm được trong lưu trữ

## Ghi chú thực hiện

**Thiết kế (2026-11-29)**

- `Post`: `Schedule`/`Unschedule` (Nháp ↔ Đã lên lịch, giờ đăng phải ở tương lai), `PublishScheduled` (giữ giờ đã hẹn làm giờ đăng), `SetExpiry`, `Pin`/`Unpin`. Không đổi schema (các cột đã có từ CT-004).
- Hẹn giờ: job định kỳ `publish-due-posts` của Worker chạy mỗi phút (`Cron.Minutely`), đăng các bài đến giờ (index `ix_posts_scheduled`). Worker báo Api qua PostgreSQL `NOTIFY cone_feed`, Api `LISTEN` và đẩy sự kiện vào hub, nên bài hẹn giờ cũng hiện ngay trên feed.
- Quyền: lên lịch cần `SchedulePost` (Owner, Moderator) và `CreatePost` trong kênh; chỉ tác giả lên lịch, đổi giờ, hủy lịch. Ghim cần `PinPost`; tối đa 3 bài ghim mỗi kênh (`409`). Ngày hết hạn: ai sửa được bài thì đặt được.
- Hết hạn: feed bỏ bài có `expires_at` đã qua; `GET /api/communities/{id}/posts/archive` liệt kê bài đã hết hạn; mở bài theo id vẫn được. (Tìm kiếm toàn văn làm ở ticket tìm kiếm.)
- Api: `POST .../posts/{id}/schedule`, `/unschedule`, `PUT .../posts/{id}/expiry`, `POST .../posts/{id}/pin`, `/unpin`, `GET .../posts/archive`; `PostResponse` thêm `ScheduledFor`, `ExpiresAt`.
- Web: trong trang soạn có phần "Thời điểm đăng và ngày hết hạn" (giờ theo múi giờ người dùng); nút "Đăng ngay" cho bài đã lên lịch; ghim/bỏ ghim trên feed (Owner/Moderator), biểu tượng ghim; trang lưu trữ; danh sách "Bản nháp và thông báo đã lên lịch của bạn" trên trang community.

**Test**: `PostTests` (Domain), `PostSchedulingTests` (Integration: bài hẹn giờ chờ rồi tự đăng; sửa, dời, hủy trước giờ; Member không lên lịch; 3 bài ghim và thứ tự; hết hạn rời feed và vào lưu trữ; Worker báo qua PostgreSQL tới client SignalR), `PostPagesTests` (bUnit). CI xanh ở run 46222078321.

## Câu hỏi mở

_Không có._
