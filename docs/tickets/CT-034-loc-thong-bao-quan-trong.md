---
id: CT-034
title: "Lọc thông báo quan trọng"
epic: EP-03
type: Story
priority: P1
points: 3
status: done
depends_on: [CT-033]
urs: [FR-27]
spec: []
sprint: 7
---

# CT-034 · Lọc thông báo quan trọng

## Tiêu chí nghiệm thu

- [x] Bộ lọc "Quan trọng" trên feed từng community. Feed tổng chưa có: **chuyển sang CT-035** (người dùng chốt 2026-11-29)
- [x] Badge đếm số bài Quan trọng/Khẩn chưa đọc

## Ghi chú thực hiện

- Người dùng chốt (2026-11-29): làm feed từng cộng đồng; feed tổng tách thành CT-035. "Chưa đọc" = **chưa mở xem chi tiết** (hoặc chưa bấm "Đã đọc").
- **Đổi cách tính "đã xem" của CT-032**: feed không còn ghi lượt xem. Lượt xem ghi khi mở trang bài (`POST .../posts/{id}/view`, gọi từ trang chi tiết) hoặc khi bấm "Đã đọc". Thống kê "Đã xem" của CT-032 theo cùng nghĩa này.
- **Api**: `GET .../posts?important=true` (cả feed kênh) chỉ trả bài Quan trọng/Khẩn; `GET .../posts/important/unread` trả `{ count }`: bài Quan trọng/Khẩn đã đăng, chưa hết hạn, không phải của mình, mình chưa mở.
- **Web**: trang chi tiết `/communities/{cid}/posts/{pid}` (bài đầy đủ, nút "Đã đọc", sửa). Thẻ trong feed rút gọn thân bài, tiêu đề và "Xem chi tiết" dẫn sang trang bài. Trang cộng đồng có nhóm nút "Tất cả / Quan trọng" (`aria-pressed`) và badge đỏ đếm bài chưa đọc.
- Không cần migration.
- File chính: `Application/Posts/{ReadService,PostService,IPostRepository,IPostReadRepository}.cs`, `Infrastructure/.../{PostRepository,PostReadRepository}.cs`, `Api/Endpoints/PostEndpoints.cs`, `Web/Components/Pages/Posts/PostDetail.razor`, `Web/Components/Posts/{PostCard,PostFeed}.razor`, `Web/Components/Pages/Communities/CommunityDetail.razor`.
- Test: `PostImportanceTests` (Api), `PostPagesTests` (bUnit).

## Câu hỏi mở

_Không có._
