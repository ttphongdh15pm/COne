---
id: CT-106
title: "Kiểm thử bảo mật"
epic: EP-11
type: NFR
priority: P0
points: 8
status: todo
depends_on: []
depends_note: "Các Story MVP"
urs: [NFR-01]
spec: [TS-16]
sprint: 8
---

# CT-106 · Kiểm thử bảo mật

## Tiêu chí nghiệm thu

- [ ] Kiểm tra theo OWASP Top 10 (XSS, IDOR, injection, CSRF...)
- [ ] Quét SAST trong CI, DAST trên Staging
- [ ] Quét lỗ hổng image container (Trivy), không còn lỗi Critical
- [ ] Container chạy user không phải root, bỏ capability không cần
- [ ] Pentest trước go-live, không còn lỗi mức High/Critical
- [ ] TLS 1.2+ ở mọi endpoint, header bảo mật (CSP, HSTS)

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
