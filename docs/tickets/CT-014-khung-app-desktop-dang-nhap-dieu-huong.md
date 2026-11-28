---
id: CT-014
title: "Khung app desktop: đăng nhập, điều hướng, khay hệ thống"
epic: EP-01
type: Story
priority: P1
points: 8
status: todo
depends_on: [CT-010, CT-016]
urs: [NFR-05]
spec: [TS-21, TS-6.1]
sprint: 9
---

# CT-014 · Khung app desktop: đăng nhập, điều hướng, khay hệ thống

## Mô tả

Là người dùng, tôi muốn mở app, đăng nhập một lần và chuyển giữa các màn hình chính.

## Tiêu chí nghiệm thu

- [ ] Đăng nhập qua trình duyệt hệ thống (PKCE + redirect loopback, client `cone-desktop`), lần sau tự đăng nhập bằng refresh token
- [ ] Refresh token lưu mã hóa (DPAPI trên Windows)
- [ ] Thanh điều hướng: Feed, Community, Lịch, Tài liệu, Đã lưu, Cài đặt
- [ ] Đóng cửa sổ thì app thu xuống khay hệ thống, vẫn nhận thông báo; có tùy chọn khởi động cùng Windows
- [ ] Tự kết nối lại SignalR khi mất mạng, hiện trạng thái "Mất kết nối"
- [ ] Test headless cho điều hướng và ViewModel đăng nhập

## Ghi chú thực hiện

- 2026-11-28: Chuyển xuống ưu tiên 2 (sprint 9): làm web trước, desktop sau (ADR-0005, NFR-05).

## Câu hỏi mở

_Không có._
