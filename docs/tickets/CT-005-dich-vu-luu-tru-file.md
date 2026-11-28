---
id: CT-005
title: "Dịch vụ lưu trữ file"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-003]
urs: [FR-30, NFR-01]
spec: [TS-9]
sprint: 1
---

# CT-005 · Dịch vụ lưu trữ file

## Tiêu chí nghiệm thu

- [ ] Kho file S3 (SeaweedFS) chạy trong container, dữ liệu trên named volume
- [ ] Code chỉ dùng API S3, đổi kho (Garage, S3 nội bộ khác) không phải sửa code
- [ ] Upload trực tiếp lên kho qua pre-signed URL
- [ ] Hỗ trợ upload nhiều phần (multipart) cho file lớn
- [ ] Mã hóa at-rest ở tầng ổ đĩa máy chủ, ghi trong runbook
- [ ] File chỉ tải được qua URL có thời hạn, đã kiểm quyền
- [ ] Giới hạn dung lượng file cấu hình được (giá trị mặc định chờ chốt ở CT-101)

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
