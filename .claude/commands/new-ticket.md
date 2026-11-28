---
description: Soạn ticket mới từ một yêu cầu
argument-hint: <mô tả yêu cầu>
---

Soạn ticket mới cho: **$ARGUMENTS**

1. Tìm yêu cầu liên quan trong `docs/URS.md`. Không có mã URS nào khớp: nói rõ, vì có thể đây là yêu cầu mới mà người dùng phải bổ sung vào URS.
2. Chọn mã: số tiếp theo trong nhóm của epic phù hợp (xem bảng trong `docs/tickets/README.md`). Không dùng lại mã đã có, kể cả trong `backlog-phase2.md`.
3. Tạo file từ `docs/tickets/_template.md`. Tiêu chí nghiệm thu phải kiểm chứng được, có con số khi có thể.
4. Điền `depends_on`, `spec`, `urs`, `points`, `sprint`.
5. Thêm một dòng vào bảng "Danh sách ticket" trong `docs/tickets/README.md`, cập nhật dòng tổng của epic.
6. Đưa bản nháp cho người dùng xem trước khi commit.
