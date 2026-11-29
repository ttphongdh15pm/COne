---
id: CT-070
title: "Bình luận theo thread và @mention"
epic: EP-07
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-030, CT-042]
urs: [FR-50]
spec: []
sprint: 6
---

# CT-070 · Bình luận theo thread và @mention

## Tiêu chí nghiệm thu

- [x] Bình luận và trả lời 1 cấp (thread)
- [x] @mention gợi ý thành viên trong community; người được nhắc nhận thông báo
- [x] Sửa/xóa bình luận của mình; Moderator xóa được mọi bình luận
- [x] Người đăng có thể tắt bình luận cho bài
- [x] Bình luận mới hiện realtime

## Ghi chú thực hiện

- **Thread 1 cấp**: trả lời một câu trả lời thì được gắn vào bình luận gốc (domain `Comment.Create`). Xóa bình luận gốc còn câu trả lời thì giữ chỗ "Bình luận này đã bị xóa".
- **Nội dung**: HTML lọc theo hồ sơ `Comment` (CT-042), cột `body_markdown` đổi thành `body_html` (bảng chưa có dữ liệu). Hiện preview link dưới mỗi bình luận.
- **@mention**: gõ `@` trong ô bình luận hiện gợi ý thành viên (JS `cone-mention.js` hỏi component Blazor, component gọi Api `members?search=`; trình duyệt không gọi Api). Lưu dạng `<span class="mention" data-user-id="…">@Tên</span>`. Server chỉ giữ mention của thành viên đang hoạt động và ghi lại tên thật (không giả mạo được), mention người ngoài thành chữ thường. Người được nhắc nhận thông báo trong app (`notifications`, loại `comment.mention`; chuông thông báo ở CT-081); không tự nhắc mình; sửa bình luận chỉ báo người mới được nhắc.
- **Quyền**: viết/sửa cần `Comment` (Member trở lên, Guest không); chỉ tác giả sửa; tác giả hoặc `DeleteAnyComment` (Moderator, Owner) xóa (xóa mềm).
- **Tắt bình luận**: người đăng (hoặc ai có `EditAnyPost`) bật/tắt; bình luận cũ vẫn hiện; tạo mới trả 409.
- **Realtime**: sự kiện `Comments` trên hub `/hubs/feed`; trang bài tải lại danh sách bình luận; feed bỏ qua sự kiện này.
- Endpoint: `GET/POST .../posts/{id}/comments`, `PUT/DELETE .../comments/{commentId}`, `PUT .../comments/settings`.
- Migration: `CommentsHtmlAndToggle` (đổi tên cột, thêm `comments.edited_at`, `posts.comments_disabled`).
- File chính: `Domain/Posts/{Comment,Post}.cs`, `Application/Posts/{CommentService,ICommentRepository}.cs`, `Infrastructure/.../CommentRepository.cs`, `Infrastructure/Content/HtmlRichText.cs`, `Api/Endpoints/CommentEndpoints.cs`, `Api/Realtime/FeedHub.cs`, `Web/Components/Posts/CommentSection.razor`, `Web/Components/RichText/RichTextEditor.razor`, `wwwroot/js/cone-mention.js`.
- Test: `CommentEndpointTests` (Api, kể cả realtime), `PostTests` (domain), `HtmlRichTextTests` (mention), `CommentSectionTests` (bUnit).
- Kiểm tay còn lại (JS trên trình duyệt): gợi ý `@` hiện đúng chỗ, chọn bằng phím Enter/mũi tên, mention chèn đúng vị trí.

## Câu hỏi mở

_Không có._
