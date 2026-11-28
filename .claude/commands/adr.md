---
description: Tạo ADR mới cho một quyết định kỹ thuật
argument-hint: <tiêu đề quyết định>
---

Tạo Architecture Decision Record cho: **$ARGUMENTS**

1. Tìm số lớn nhất trong `docs/adr/NNNN-*.md`, dùng số tiếp theo (4 chữ số).
2. Sao chép cấu trúc của `docs/adr/0000-template.md`. Tên file: `NNNN-<slug-tieng-viet-khong-dau>.md`.
3. Viết bằng tiếng Việt: bối cảnh (dẫn chiếu `TS-x`, `NFR-x`, ticket), ít nhất 2 phương án có ưu/nhược điểm, quyết định, hệ quả.
4. Trạng thái `Proposed`. Chỉ đổi thành `Accepted` khi người dùng đồng ý.
5. Nếu quyết định làm thay đổi `docs/TECH_SPEC.md`: sửa mục liên quan và thêm dòng "Xem ADR-NNNN".
6. ADR thay thế ADR cũ: đổi trạng thái ADR cũ thành `Superseded by ADR-NNNN`.
