---
id: CT-008
title: "Sao lưu và khôi phục"
epic: EP-00
type: Tech
priority: P0
points: 4
status: todo
depends_on: [CT-003]
urs: [NFR-09]
spec: [TS-15]
sprint: 1
---

# CT-008 · Sao lưu và khôi phục

## Tiêu chí nghiệm thu

- [ ] Container `backup` chạy `pg_dump` hằng ngày, giữ tối thiểu 30 ngày
- [ ] Dữ liệu SeaweedFS sao chép hằng ngày sang ổ/máy chủ thứ hai
- [ ] Backup lưu ngoài máy chủ chạy ứng dụng
- [ ] Có runbook khôi phục; diễn tập khôi phục thành công trên Staging
- [ ] Ghi rõ RPO / RTO mục tiêu (đề xuất RPO 24h, RTO 4h, chờ duyệt)

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
