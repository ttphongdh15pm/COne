---
id: CT-004
title: "Thiết kế CSDL lõi"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-001]
urs: [FR-03, FR-10, FR-20, FR-30, FR-40]
spec: [TS-7]
sprint: 1
---

# CT-004 · Thiết kế CSDL lõi

## Mô tả

Lược đồ cho User, Role, Community, Channel, Membership, Post, Attachment, Document, Folder, Event, Recurrence, Reminder, RSVP, Comment, Reaction, Notification, AuditLog.

## Tiêu chí nghiệm thu

- [ ] ERD được duyệt
- [ ] Migration chạy được từ CSDL trống
- [ ] Mọi cột thời gian lưu UTC (`timestamptz` hoặc tương đương)
- [ ] Soft delete cho Post, Document, Event, Comment
- [ ] Index cho các truy vấn feed, lịch, thành viên

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
