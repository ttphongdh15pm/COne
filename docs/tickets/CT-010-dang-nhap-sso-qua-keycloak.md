---
id: CT-010
title: "Đăng nhập SSO qua Keycloak"
epic: EP-01
type: Story
priority: P0
points: 8
status: todo
depends_on: [CT-004, CT-009]
urs: [FR-01]
spec: [TS-6.1]
sprint: 2
---

# CT-010 · Đăng nhập SSO qua Keycloak

## Mô tả

Là người dùng, tôi muốn đăng nhập bằng tài khoản công ty để không phải nhớ thêm mật khẩu.

## Tiêu chí nghiệm thu

- [ ] Keycloak chạy trong container, realm và client cấu hình bằng file import trong Git
- [ ] Keycloak liên kết AD/LDAP nội bộ; không có AD thì dùng tài khoản nội bộ của Keycloak
- [ ] Ứng dụng đăng nhập qua OpenID Connect
- [ ] Lần đăng nhập đầu tự tạo user từ claim (tên, email)
- [ ] Chỉ chấp nhận domain email nằm trong danh sách cho phép
- [ ] Access token ngắn hạn (≤ 1h) + refresh token; đăng xuất thu hồi refresh token
- [ ] App desktop dùng PKCE, mở trình duyệt hệ thống, nhận kết quả qua redirect loopback
- [ ] Refresh token lưu mã hóa (DPAPI trên Windows)

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
