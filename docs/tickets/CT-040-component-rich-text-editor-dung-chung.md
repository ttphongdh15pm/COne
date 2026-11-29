---
id: CT-040
title: "Component rich text editor dùng chung"
epic: EP-04
type: Tech
priority: P0
points: 8
status: in-progress
depends_on: [CT-002]
urs: [FR-25]
spec: [TS-8]
sprint: 3
---

# CT-040 · Component rich text editor dùng chung

## Mô tả

Một editor dùng cho thông báo, mô tả sự kiện và bình luận, cấu hình được bộ công cụ.

## Tiêu chí nghiệm thu

- [ ] Hỗ trợ: đậm, nghiêng, gạch chân, gạch ngang, màu chữ, highlight, tiêu đề H1–H3, danh sách có/không thứ tự, bảng, trích dẫn, khối code, link
- [ ] Phím tắt chuẩn (Ctrl/Cmd + B, I, U, K) và cú pháp Markdown nhanh (`**`, `#`, `-`)
- [ ] Dán từ Word/trình duyệt giữ định dạng cơ bản, loại bỏ style lạ
- [ ] Lưu nội dung dạng HTML đã lọc theo whitelist (ADR-0006, người dùng chọn 2026-11-29 thay cho Markdown); server sinh bản chữ thuần
- [ ] Sanitize phía server chống XSS (whitelist thẻ và thuộc tính)
- [ ] Hiển thị giống nhau giữa editor, màn hình xem và email

## Ghi chú kỹ thuật

xem TS-8.

## Ghi chú thực hiện

_Claude ghi kế hoạch, quyết định, file đã đổi và link PR tại đây._

## Câu hỏi mở

_Không có._
