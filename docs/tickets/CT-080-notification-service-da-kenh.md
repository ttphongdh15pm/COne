---
id: CT-080
title: "Notification service đa kênh"
epic: EP-08
type: Tech
priority: P0
points: 8
status: todo
depends_on: [CT-006]
urs: [FR-60, NFR-03]
spec: [TS-11]
sprint: 3
---

# CT-080 · Notification service đa kênh

## Mô tả

Service trung tâm nhận sự kiện (bài mới, nhắc lịch, mention...) và phân phối qua toast desktop (SignalR), email, in-app.

## Tiêu chí nghiệm thu

- [ ] Template thông báo theo loại sự kiện, đa ngôn ngữ
- [ ] Thông báo realtime qua SignalR, nhiều bản sao `api` dùng Redis backplane
- [ ] App desktop hiện toast của hệ điều hành, chạy nền ở khay hệ thống
- [ ] Email qua SMTP nội bộ (Dev dùng Mailpit), có link hủy đăng ký theo loại
- [ ] Gom (batch) nhiều thông báo nhỏ để tránh làm phiền
- [ ] Lưu trạng thái gửi từng người: chờ / đã gửi / lỗi / đã mở
- [ ] Retry và dead-letter theo CT-006
- [ ] Bài Khẩn (CT-033): toast mức ưu tiên cao, gửi cả khi người dùng tắt thông báo hoặc đang giờ yên lặng (TS-11.4)

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
