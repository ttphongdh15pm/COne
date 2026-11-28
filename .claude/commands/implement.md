---
description: Thực hiện trọn một ticket theo quy trình trong CLAUDE.md
argument-hint: CT-xxx
---

Thực hiện ticket **$ARGUMENTS** theo đúng "Quy trình làm một ticket" trong `CLAUDE.md`.

## 1. Chuẩn bị
- Mở `docs/tickets/$ARGUMENTS-*.md`. Không tìm thấy thì dừng và báo.
- Đọc các mục `spec` (trong `docs/TECH_SPEC.md`), mã `urs` (trong `docs/URS.md`) và ADR liên quan.
- Kiểm tra `depends_on`: ticket nào chưa `done` thì **dừng**, liệt kê ra, hỏi người dùng có làm tiếp không.
- `type: Non-tech`: chỉ hỗ trợ soạn tài liệu, không viết code, không đổi `status`.
- `git status` phải sạch. Tạo nhánh từ `main` mới nhất theo quy tắc trong `CLAUDE.md`: `Features/$ARGUMENTS-<slug-ngan>` cho tính năng mới, `Bugfixes/...` cho sửa lỗi, `Improvements/...` cho kỹ thuật, hạ tầng, refactor, CI, tài liệu.

## 2. Kế hoạch
- Đặt `status: in-progress`.
- Ghi vào mục "Ghi chú thực hiện": file sẽ tạo/sửa, test sẽ viết cho từng tiêu chí nghiệm thu, rủi ro.
- Ticket từ 8 điểm trở lên, hoặc kế hoạch đụng hơn khoảng 15 file: trình kế hoạch và **chờ người dùng đồng ý** trước khi code.
- Có điểm mơ hồ ảnh hưởng nghiệp vụ: ghi vào "Câu hỏi mở", đặt `status: blocked`, hỏi người dùng, dừng.

## 3. Làm
- Viết test trước theo tiêu chí nghiệm thu, chạy để thấy test đỏ.
- Viết code đến khi xanh. Commit nhỏ theo từng bước hợp lý (`feat($ARGUMENTS): ...`, `test($ARGUMENTS): ...`).

## 4. Kiểm tra (bắt buộc, không bỏ bước)
```bash
dotnet format
dotnet build      # phải 0 warning
dotnet test       # nếu không có Docker: --filter "Category!=Integration" và ghi rõ trong PR
```
Đổi `deploy/`: chạy thêm `docker compose -f deploy/compose.yaml -f deploy/compose.dev.yaml config -q`.

## 5. Review
- Gọi subagent `code-reviewer` với diff so với `main`. Sửa mọi lỗi Blocker và Major.
- Gọi subagent `acceptance-checker` với mã ticket. Mọi tiêu chí phải `PASS` hoặc có lý do rõ ràng.

## 6. Kết thúc
- Tick các tiêu chí đã đạt trong file ticket; đặt `status: review`; bổ sung "Ghi chú thực hiện" (đã làm gì, quyết định nào, cách kiểm tra thủ công nếu có).
- Có quyết định kỹ thuật mới: cập nhật `docs/TECH_SPEC.md` hoặc tạo ADR bằng `/adr`.
- Hỏi người dùng trước khi `git push` và `gh pr create`. PR dùng template trong `.github/pull_request_template.md`.
- Báo lại cho người dùng trong vài dòng: đã làm gì, test nào, còn gì chưa xong.
