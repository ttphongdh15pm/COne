---
id: CT-007
title: "Logging, monitoring, cảnh báo"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-003]
urs: [NFR-09]
spec: [TS-14]
sprint: 1
---

# CT-007 · Logging, monitoring, cảnh báo

## Tiêu chí nghiệm thu

- [ ] Prometheus, Grafana, Loki chạy bằng container trong cùng stack
- [ ] Log có cấu trúc (JSON), có correlation ID xuyên suốt request
- [ ] Metric: tỷ lệ lỗi API, độ trễ p95, độ dài hàng đợi, tỷ lệ gửi thất bại, dung lượng ổ đĩa
- [ ] Cảnh báo qua email nội bộ theo ngưỡng trong TS-14
- [ ] Không ghi dữ liệu nhạy cảm (token, mật khẩu, nội dung file) vào log

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
