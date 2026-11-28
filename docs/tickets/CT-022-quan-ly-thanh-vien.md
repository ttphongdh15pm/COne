---
id: CT-022
title: "Quản lý thành viên"
epic: EP-02
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-020]
urs: [FR-12]
spec: [TS-6.3]
sprint: 2
---

# CT-022 · Quản lý thành viên

## Tiêu chí nghiệm thu

- [x] Mời người đã có tài khoản (tìm theo tên/email, một hoặc nhiều người, dán danh sách email), chọn vai trò khi mời; người được mời nhận thông báo và chấp nhận/từ chối trong app, không gửi email (quyết định của người dùng 2026-11-29)
- [x] Duyệt/từ chối yêu cầu tham gia, người xin nhận thông báo kết quả
- [x] Đổi vai trò thành viên, xóa thành viên
- [x] Thành viên tự rời community (trừ Owner cuối cùng)
- [x] Danh sách thành viên có tìm kiếm và phân trang

## Ghi chú thực hiện

**Quyết định của người dùng (2026-11-29)**: chỉ mời người đã có trong hệ thống; người được mời nhận thông báo trong app và tự chấp nhận; không dùng email. Người mời chọn vai trò khi mời, và người quản lý thành viên được đổi vai trò hoặc xóa.

**Thiết kế**

- Domain: `Invitation` (Pending → Accepted/Declined/Cancelled), `JoinRequest` (Pending → Approved/Rejected), `Membership.ChangeRole`, `PermissionMatrix.CanAssignRole`.
  Bảng mới `invitations`, `join_requests` (migration `AddInvitationsAndJoinRequests`), mỗi người chỉ có một lời mời/yêu cầu đang chờ trong một community (partial unique index).
- Vai trò khi mời: Owner chọn mọi vai trò, Moderator chỉ Member hoặc Guest; Guest phải có ngày hết hạn (hết ngày đó theo múi giờ người dùng).
- Đổi vai trò: chỉ Owner (`ChangeRoles` theo ma trận TS-6.3 đã duyệt). Xóa thành viên: Owner xóa mọi người, Moderator xóa Member/Guest (`ManageMembers` + `CanRemoveMember`).
- Owner cuối cùng không được hạ vai trò, bị xóa hay tự rời (`409`).
- Thông báo trong app: ghi vào bảng `notifications` (loại `community.invitation`, `community.invitation.accepted/declined`, `community.join.requested/approved/rejected`, `community.member.removed`). Chuông thông báo hiển thị ở CT-081; trước đó lời mời hiện ở trang Communities ("Lời mời dành cho bạn") và trạng thái yêu cầu hiện trên thẻ community ("Đang chờ duyệt").
- Danh sách thành viên: tìm theo tên/email (ILIKE), phân trang 20/trang (tối đa 100), thành viên đều xem được (`ReadPosts`).
- Admin hệ thống được coi như Owner.

**Api**: `GET .../members`, `PUT .../members/{userId}/role`, `DELETE .../members/{userId}`, `POST .../leave`, `GET|POST .../invitations`, `DELETE .../invitations/{id}`,
`GET|POST .../join-requests`, `POST .../join-requests/{id}/approve|reject`, `GET /api/me/invitations`, `POST /api/me/invitations/{id}/accept|decline`, `GET /api/users?search=`.

**Web**: trang `/communities/{id}/members` (danh sách, tìm, phân trang, mời, duyệt yêu cầu, lời mời đang chờ, đổi vai trò, xóa có xác nhận); nút "Rời community" có xác nhận; lời mời và nút "Xin tham gia" ở trang Communities.

**Kiểm tra**: CI xanh ở run 46203732761: 10 test tích hợp `MemberEndpointTests` với PostgreSQL thật, 14 test bUnit `MemberPagesTests`.

**Test**: `InvitationTests`, `JoinRequestTests`, `MembershipRoleTests`, `MemberEndpointTests` (Integration), `MemberPagesTests` (bUnit), `MigrationTests` (thêm kiểm tra model không lệch migration).

## Câu hỏi mở

- Moderator hiện chỉ mời (Member/Guest) và xóa Member/Guest; đổi vai trò vẫn chỉ Owner theo ma trận TS-6.3. Nếu muốn Moderator đổi vai trò Member ↔ Guest thì cần sửa ma trận.
