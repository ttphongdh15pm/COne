---
id: CT-017
title: "Đăng nhập web qua Keycloak và gọi Api"
epic: EP-01
type: Story
priority: P0
points: 8
status: in-progress
depends_on: [CT-010, CT-016]
urs: [FR-01, NFR-01]
spec: [TS-6.1, TS-23]
sprint: 2
---

# CT-017 · Đăng nhập web qua Keycloak và gọi Api

## Mô tả

Là người dùng, tôi muốn đăng nhập trang web bằng tài khoản công ty, và trang web gọi Api thay mặt tôi.

## Tiêu chí nghiệm thu

- [x] `COne.Web` đăng nhập bằng OpenID Connect (Authorization Code + PKCE) với Keycloak; cookie phiên `HttpOnly`, `Secure`, `SameSite=Lax`
- [x] Token chỉ nằm phía server (mô hình BFF), không xuống trình duyệt
- [x] Typed `HttpClient` gọi Api tự gắn access token và tự làm mới token khi hết hạn
- [ ] Chưa đăng nhập thì chuyển tới trang đăng nhập; đăng xuất thì xóa phiên ở cả web và Keycloak
- [ ] Ngôn ngữ sau khi đăng nhập lấy theo `users.locale` nếu người dùng chưa chọn bằng cookie
- [x] Test: trang yêu cầu đăng nhập trả về chuyển hướng tới Keycloak; client gọi Api có header `Authorization`

## Ghi chú thực hiện

- 2026-11-28: Code xong, CI xanh ở `fdf6536` (lần đầu đỏ vì đăng xuất không từ chối request thiếu antiforgery token; đã sửa):
  - `src/COne.Web/Authentication/`: `WebAuthentication` (cookie + OIDC, đăng nhập/đăng xuất), `TokenStore`, `AccessTokenProvider`, `KeycloakTokenRefresher`, `SignInCompletion`
  - `src/COne.Web/Api/ConeApiClient.cs`; trang `/account/denied`; menu người dùng ở header; mọi trang có `[Authorize]`
  - Test: luồng chuyển hướng tới Keycloak (PKCE), trang công khai, antiforgery khi đăng xuất, kiểm tra domain lúc đăng nhập, làm mới token, gắn token khi gọi Api
  - Compose: biến môi trường cho web, forwarded headers
- Còn lại (MANUAL, cần `compose up`): đăng nhập và đăng xuất thật với Keycloak; kiểm tra ngôn ngữ lấy từ `users.locale` ở lần đăng nhập đầu.

## Câu hỏi mở

_Không có._
