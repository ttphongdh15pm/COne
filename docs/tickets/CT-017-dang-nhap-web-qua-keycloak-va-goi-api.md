---
id: CT-017
title: "Đăng nhập web qua Keycloak và gọi Api"
epic: EP-01
type: Story
priority: P0
points: 8
status: todo
depends_on: [CT-010, CT-016]
urs: [FR-01, NFR-01]
spec: [TS-6.1, TS-23]
sprint: 2
---

# CT-017 · Đăng nhập web qua Keycloak và gọi Api

## Mô tả

Là người dùng, tôi muốn đăng nhập trang web bằng tài khoản công ty, và trang web gọi Api thay mặt tôi.

## Tiêu chí nghiệm thu

- [ ] `COne.Web` đăng nhập bằng OpenID Connect (Authorization Code + PKCE) với Keycloak; cookie phiên `HttpOnly`, `Secure`, `SameSite=Lax`
- [ ] Token chỉ nằm phía server (mô hình BFF), không xuống trình duyệt
- [ ] Typed `HttpClient` gọi Api tự gắn access token và tự làm mới token khi hết hạn
- [ ] Chưa đăng nhập thì chuyển tới trang đăng nhập; đăng xuất thì xóa phiên ở cả web và Keycloak
- [ ] Ngôn ngữ sau khi đăng nhập lấy theo `users.locale` nếu người dùng chưa chọn bằng cookie
- [ ] Test: trang yêu cầu đăng nhập trả về chuyển hướng tới Keycloak; client gọi Api có header `Authorization`

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
