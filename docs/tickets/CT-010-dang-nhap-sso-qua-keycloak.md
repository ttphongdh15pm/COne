---
id: CT-010
title: "Đăng nhập SSO qua Keycloak"
epic: EP-01
type: Story
priority: P0
points: 8
status: in-progress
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
- [x] Api chấp nhận token OpenID Connect từ Keycloak; mọi endpoint mặc định bắt đăng nhập (đăng nhập phía web: CT-017)
- [x] Lần đăng nhập đầu tự tạo user từ claim (tên, email)
- [x] Chỉ chấp nhận domain email nằm trong danh sách cho phép (mặc định `tma.com.vn`, cấu hình được)
- [ ] Access token ngắn hạn (≤ 1h) + refresh token; đăng xuất thu hồi refresh token

## Ghi chú thực hiện

- 2026-11-28: Chia ticket theo đề xuất: CT-010 chỉ làm phía server; đăng nhập web ở CT-017; đăng nhập desktop (PKCE, lưu token mã hóa) chuyển sang CT-014.
- Người dùng chốt domain: `@tma.com.vn`, phải cấu hình được.
- Code xong, CI xanh ở `f7c1da5`:
  - `deploy/keycloak/import/cone-realm.json`, compose dùng `--import-realm`
  - `src/COne.Api/Authentication/AuthenticationSetup.cs`: kiểm tra JWT, fallback policy
  - `src/COne.Application/Users/`: `EmailDomainPolicy`, `UserProvisioning`, port `IUserRepository`
  - `GET /api/me` trong `src/COne.Api/Endpoints/MeEndpoints.cs`
  - Test: `COne.Application.Tests`, `MeEndpointTests` (Testcontainers, token ký bằng khóa test)
- Còn lại (MANUAL, cần `compose up`): Keycloak import realm và cấp token thật; thời hạn token và thu hồi refresh token khi đăng xuất (đã cấu hình trong realm, chưa chạy thử); kết nối AD/LDAP (chờ câu trả lời).

## Câu hỏi mở

- Tổ chức có AD/LDAP để Keycloak lấy tài khoản không? Chưa có câu trả lời; hiện người dùng được tạo thẳng trong Keycloak.
