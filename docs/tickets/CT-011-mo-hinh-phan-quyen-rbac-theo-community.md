---
id: CT-011
title: "Mô hình phân quyền RBAC theo community/kênh"
epic: EP-01
type: Tech
priority: P0
points: 8
status: done
depends_on: [CT-004, CT-010]
urs: [FR-03]
spec: [TS-6.2, TS-6.3]
sprint: 2
---

# CT-011 · Mô hình phân quyền RBAC theo community/kênh

## Mô tả

Kiểm quyền ở 2 tầng: vai trò hệ thống (Admin) và vai trò trong từng community (Owner, Moderator, Member, Guest).

## Tiêu chí nghiệm thu

- [x] Ma trận quyền được duyệt (thao tác × vai trò), lưu trong tài liệu và cấu hình
- [x] Middleware/policy kiểm quyền dùng chung cho mọi API
- [x] Owner có thể bật/tắt quyền "Member được đăng bài" cho từng kênh
- [x] Guest có ngày hết hạn; hết hạn tự mất quyền
- [x] Test tự động cho từng ô của ma trận quyền

## Ghi chú thực hiện

- 2026-11-28: Người dùng duyệt ma trận quyền ở TS-6.3.
- Kế hoạch code sau khi duyệt (chia 2 phần, mỗi phần một lần đẩy code):
  1. Domain: `CommunityPermission` (enum thao tác) + `PermissionMatrix` (bảng tra theo vai trò, Guest hết hạn), test cho từng ô của ma trận.
  2. Application: `IPermissionService.CanAsync(userId, communityId, permission)`; Api: helper `RequirePermission(...)` dùng chung cho mọi endpoint, 403/404 theo TS-6.3; vai trò Admin từ claim `realm_access.roles` của Keycloak.
- Cờ "Member được đăng bài" theo kênh đã có ở `channels.members_can_post` (CT-004).
- Xong cả 2 phần, CI xanh ở `6ba5367`: `PermissionMatrix`, `CommunityPermission`, `Channel.SetMembersCanPost`; `CommunityAuthorizer`, port `ICommunityAccessReader` + `CommunityAccessReader` (EF); `CurrentUserResolver` (role `cone-admin`), `CommunityPermissionFilter` + `RequireCommunityPermission`. Realm có thêm role `cone-admin`.
- Test: `PermissionMatrixTests` (từng ô của ma trận), `CommunityAuthorizerTests`, `CommunityPermissionFilterTests`, `CommunityAccessReaderTests` (PostgreSQL thật).
- Bật/tắt "Member được đăng bài": đã có ở Domain (`Channel.SetMembersCanPost`) và trong bảng quyền (`ManageChannels`); endpoint và màn hình làm ở CT-021.
- Đóng ticket: người dùng làm việc thẳng trên `main`, không cần PR.

## Câu hỏi mở

_Không có._
