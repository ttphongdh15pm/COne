---
id: CT-033
title: "Đánh dấu thông báo Quan trọng / Khẩn"
epic: EP-03
type: Story
priority: P0
points: 8
status: done
depends_on: [CT-030, CT-080]
urs: [FR-26]
spec: [TS-8, TS-11.4]
sprint: 4
---

# CT-033 · Đánh dấu thông báo Quan trọng / Khẩn

## Mô tả

Là Moderator, tôi muốn đánh dấu mức độ để thông báo quan trọng không bị bỏ sót.

## Tiêu chí nghiệm thu

- [x] 3 mức: Bình thường / Quan trọng / Khẩn
- [x] Quan trọng: nhãn và viền màu cam; Khẩn: nhãn và viền màu đỏ, kèm icon
- [x] Bài Quan trọng/Khẩn hiển thị trên các bài thường trong feed (sau bài ghim)
- [x] Bài Khẩn bắt buộc bật xác nhận đã đọc
- [ ] Bài Khẩn hiện toast desktop mức ưu tiên cao; vẫn gửi khi người dùng tắt thông báo hoặc đang giờ yên lặng (người dùng chốt 2026-11-29). **Chuyển sang CT-080** (chưa có dịch vụ thông báo)
- [x] Chỉ Owner/Moderator được chọn mức Khẩn
- [x] Màu không phải là tín hiệu duy nhất (có chữ và icon) để đạt WCAG

## Ghi chú thực hiện

- Người dùng chọn làm CT-033 trước CT-080 (dù `depends_on` có CT-080); phần toast chuyển thành tiêu chí của CT-080. Câu hỏi mở số 1 của URS: bài Khẩn **luôn được gửi** (ghi ở TS-11.4; URS do người dùng tự cập nhật).
- **Quyền**: Quan trọng cần `MarkImportant` (Owner/Moderator, hoặc Member ở kênh cho phép thành viên đăng); Khẩn cần `MarkUrgent` (Owner/Moderator). Chỉ kiểm khi mức độ thay đổi, nên moderator sửa bài người khác vẫn giữ được mức cũ. Sai quyền trả 403; giá trị lạ trả 400.
- **Khẩn bắt buộc xác nhận**: domain tự bật `RequiresReadConfirmation` khi tạo hoặc chuyển sang Khẩn, không tắt được khi còn Khẩn; hạ mức xuống vẫn giữ xác nhận (người đọc đã được yêu cầu).
- **Feed**: ghim → Khẩn → Quan trọng → còn lại, mới nhất trước trong từng nhóm.
- **Web**: ô chọn "Mức độ" trong trình soạn (Khẩn chỉ hiện với Owner/Moderator); chọn Khẩn thì ô xác nhận bị khóa ở trạng thái bật. Thẻ bài có viền trái cam/đỏ và nhãn có icon + chữ (WCAG 1.4.1).
- Không cần migration (cột `importance` có sẵn từ `InitialSchema`).
- File chính: `Domain/Posts/Post.cs`, `Application/Posts/PostService.cs`, `Infrastructure/.../PostRepository.cs`, `Api/Endpoints/PostEndpoints.cs`, `Contracts/Posts/PostContracts.cs`, `Web/Components/Posts/PostCard.razor`, `Web/Components/Pages/Posts/PostComposer.razor`, `wwwroot/app.css`.
- Test: `PostTests` (domain), `PostImportanceTests` (Api), `PostPagesTests` (bUnit).
- Kiểm tay còn lại: độ tương phản màu nhãn trên theme thật.

## Câu hỏi mở

_Không có._
