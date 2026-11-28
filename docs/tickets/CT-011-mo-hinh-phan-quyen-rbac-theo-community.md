---
id: CT-011
title: "Mô hình phân quyền RBAC theo community/kênh"
epic: EP-01
type: Tech
priority: P0
points: 8
status: todo
depends_on: [CT-004, CT-010]
urs: [FR-03]
spec: [TS-6.2]
sprint: 2
---

# CT-011 · Mô hình phân quyền RBAC theo community/kênh

## Mô tả

Kiểm quyền ở 2 tầng: vai trò hệ thống (Admin) và vai trò trong từng community (Owner, Moderator, Member, Guest).

## Tiêu chí nghiệm thu

- [ ] Ma trận quyền được duyệt (thao tác × vai trò), lưu trong tài liệu và cấu hình
- [ ] Middleware/policy kiểm quyền dùng chung cho mọi API
- [ ] Owner có thể bật/tắt quyền "Member được đăng bài" cho từng kênh
- [ ] Guest có ngày hết hạn; hết hạn tự mất quyền
- [ ] Test tự động cho từng ô của ma trận quyền

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
