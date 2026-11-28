---
description: Gợi ý ticket nên làm tiếp theo (không viết code)
---

Tìm ticket nên làm tiếp trong `docs/tickets/`. **Không sửa file, không viết code.**

1. Đọc frontmatter của mọi file `docs/tickets/CT-*.md`.
2. Liệt kê ticket đang `in-progress`, `review` hoặc `blocked` (kèm lý do blocked ở mục "Câu hỏi mở").
3. Chọn ứng viên: `status: todo`, `type` khác `Non-tech`, mọi ticket trong `depends_on` đã `done`.
4. Sắp xếp theo: `sprint` nhỏ trước, rồi `priority` (P0 trước P1), rồi mã ticket.
5. Trả lời ngắn gọn:
   - Bảng 3–5 ứng viên đầu: mã, tiêu đề, điểm, lý do sẵn sàng
   - Đề xuất **một** ticket và một câu vì sao
   - Ticket `Non-tech` đang chặn ticket kỹ thuật (nếu có), để người dùng xử lý
   - Câu lệnh để bắt đầu: `/implement CT-xxx`

Nếu chưa ticket nào `done` và CT-000 còn `todo`, đề xuất CT-000.
