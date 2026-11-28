---
id: CT-004
title: "Thiết kế CSDL lõi"
epic: EP-00
type: Tech
priority: P0
points: 5
status: in-progress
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
- [x] Migration chạy được từ CSDL trống
- [x] Mọi cột thời gian lưu UTC (`timestamptz` hoặc tương đương)
- [x] Soft delete cho Post, Document, Event, Comment
- [x] Index cho các truy vấn feed, lịch, thành viên

## Ghi chú thực hiện

- 2026-11-28: Xong phần code, CI xanh ở commit `cc488b4`:
  - 17 bảng (users, communities, channels, memberships, posts, post_reads, attachments, comments, reactions, folders, documents, events, event_exceptions, reminders, rsvps, notifications, audit_logs) trong `src/COne.Domain` và `src/COne.Infrastructure/Persistence/Configurations`
  - Migration `InitialSchema` sinh bằng workflow `.github/workflows/ef-migration.yml`
  - Test: `ModelConventionTests` (snake_case, `timestamptz`, xóa mềm, index), `MigrationTests` (chạy migration trên PostgreSQL thật, ẩn bản ghi đã xóa mềm)
  - "Role" là enum `MembershipRole`; quyền Admin hệ thống nằm ở Keycloak. Bảng phụ (bookmarks, join_requests, share_links...) để ticket tính năng tạo sau
- Còn lại: **người dùng duyệt ERD** (xem TS-7).

## Câu hỏi mở

_Không có._
