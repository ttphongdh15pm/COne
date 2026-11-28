---
id: CT-103
title: "Giới hạn tần suất gửi (chống spam)"
epic: EP-10
type: Tech
priority: P0
points: 3
status: todo
depends_on: [CT-080]
urs: [FR-84]
spec: [TS-16]
sprint: 7
---

# CT-103 · Giới hạn tần suất gửi (chống spam)

## Tiêu chí nghiệm thu

- [ ] Giới hạn số bài/sự kiện gửi toàn community mỗi giờ, cấu hình theo community
- [ ] Giới hạn số lần "nhắc lại" (1 lần / 24h như CT-032, CT-063)
- [ ] Rate limit API theo user và IP, trả 429 kèm `Retry-After`

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
