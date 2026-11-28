---
id: CT-003
title: "Môi trường Dev / Staging / Production và CD"
epic: EP-00
type: Tech
priority: P0
points: 5
status: todo
depends_on: [CT-002]
urs: [NFR-09]
spec: [TS-4]
sprint: 1
---

# CT-003 · Môi trường Dev / Staging / Production và CD

## Tiêu chí nghiệm thu

- [ ] Dev chạy trên Docker Desktop hoặc Podman Desktop; Staging và Production chạy trên máy chủ Linux nội bộ (Docker Engine hoặc Podman)
- [ ] Cấu hình môi trường bằng file compose chồng lớp (`compose.yaml` + `compose.<env>.yaml`), lưu trong Git
- [ ] Deploy tự động lên Staging khi merge vào `main`; Production cần phê duyệt thủ công
- [ ] Rollback được bằng cách đổi tag image
- [ ] Secret qua Docker/Podman secrets, không nằm trong repo

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
