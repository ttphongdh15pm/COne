---
id: CT-011
title: "Mô hình phân quyền RBAC theo community/kênh"
epic: EP-01
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-004, CT-010]
urs: [FR-03]
spec: [TS-6.2, TS-6.3]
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

- 2026-11-28: Soạn ma trận quyền đề xuất ở TS-6.3, **chờ người dùng duyệt** trước khi viết code.
- Kế hoạch code sau khi duyệt (chia 2 phần, mỗi phần một lần đẩy code):
  1. Domain: `CommunityPermission` (enum thao tác) + `PermissionMatrix` (bảng tra theo vai trò, Guest hết hạn), test cho từng ô của ma trận.
  2. Application: `IPermissionService.CanAsync(userId, communityId, permission)`; Api: helper `RequirePermission(...)` dùng chung cho mọi endpoint, 403/404 theo TS-6.3; vai trò Admin từ claim `realm_access.roles` của Keycloak.
- Cờ "Member được đăng bài" theo kênh đã có ở `channels.members_can_post` (CT-004).

## Câu hỏi mở

_Không có._
