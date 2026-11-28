---
id: CT-015
title: "Bộ cài và tự cập nhật app desktop"
epic: EP-01
type: Tech
priority: P1
points: 5
status: todo
depends_on: [CT-014, CT-009]
urs: [NFR-05, NFR-10]
spec: [TS-21, TS-5]
sprint: 9
---

# CT-015 · Bộ cài và tự cập nhật app desktop

## Tiêu chí nghiệm thu

- [ ] Velopack tạo bộ cài Windows, cài không cần quyền admin
- [ ] Feed cập nhật là file tĩnh phục vụ qua Caddy tại `/updates`
- [ ] App kiểm tra bản mới khi khởi động, tải nền, cập nhật khi người dùng khởi động lại
- [ ] CI build bộ cài khi tạo tag `desktop-v*`
- [ ] Ký số bộ cài nếu có chứng thư (câu hỏi mở TS-20)

## Ghi chú thực hiện

- 2026-11-28: Chuyển xuống ưu tiên 2 (sprint 9): làm web trước, desktop sau (ADR-0005, NFR-05).

## Câu hỏi mở

_Không có._
