# URS – COne (Thông báo, Tài liệu, Nhắc lịch)

- **Phiên bản:** 1.3
- **Ngày:** 2026-11-28
- **Tham chiếu:** MS Teams Community
- **Đặc tả kỹ thuật:** `TECH_SPEC.md`

---

## 1. Tổng quan

Ứng dụng giúp tổ chức đăng thông báo, chia sẻ tài liệu và nhắc lịch cho từng cộng đồng (community), tương tự MS Teams Community. Làm **bản web trước** (chạy trên trình duyệt), sau đó đến **ứng dụng desktop** (ưu tiên Windows); mobile để giai đoạn sau.

### 1.1 Mục tiêu

- Một nơi tập trung cho thông báo, tài liệu và sự kiện của từng cộng đồng
- Thông tin đến đúng người, đúng lúc, có xác nhận đã đọc
- Kiểm soát quyền truy cập và lưu vết đầy đủ

### 1.2 Vai trò người dùng

| Vai trò | Quyền chính |
| --- | --- |
| Admin hệ thống | Quản lý toàn bộ người dùng, community, cấu hình, audit log |
| Owner community | Tạo, cấu hình community, chỉ định Moderator, đăng thông báo và lịch cho toàn community |
| Moderator | Kiểm duyệt nội dung, đăng thông báo, quản lý tài liệu và thành viên |
| Member | Xem, bình luận, tải tài liệu, phản hồi sự kiện; đăng bài nếu được cho phép |
| Guest | Chỉ xem nội dung được chia sẻ, có thời hạn |

---

## 2. Yêu cầu chức năng

Cột Ưu tiên: **MVP** = làm trong bản đầu, **GĐ2** = giai đoạn sau.

### 2.1 Người dùng & phân quyền

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-01 | Đăng nhập một lần (SSO) bằng tài khoản nội bộ của tổ chức | MVP |
| FR-02 | Xác thực đa yếu tố (MFA) | GĐ2 |
| FR-03 | Phân quyền theo vai trò và theo từng community/kênh | MVP |
| FR-04 | Quản lý hồ sơ cá nhân, ngôn ngữ, múi giờ | MVP |

### 2.2 Community & kênh

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-10 | Tạo community công khai, riêng tư hoặc chỉ mời | MVP |
| FR-11 | Chia kênh/chủ đề trong mỗi community | MVP |
| FR-12 | Mời, duyệt yêu cầu tham gia, xóa thành viên | MVP |
| FR-13 | Đồng bộ thành viên từ nhóm AD/phòng ban | GĐ2 |

### 2.3 Thông báo (Announcement)

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-20 | Soạn bài rich text, ảnh bìa, đính kèm file | MVP |
| FR-21 | Hẹn giờ đăng, ghim bài, ngày hết hạn | MVP |
| FR-22 | Đăng cùng lúc cho nhiều community | GĐ2 |
| FR-23 | Theo dõi người đã xem, yêu cầu xác nhận "Đã đọc" | MVP |
| FR-24 | Quy trình duyệt bài trước khi đăng | GĐ2 |
| FR-25 | Định dạng nội dung: đậm, nghiêng, gạch chân, gạch ngang, màu chữ/highlight, tiêu đề, danh sách, bảng, trích dẫn, code, link | MVP |
| FR-26 | Đánh dấu mức độ Quan trọng / Khẩn: nhãn và màu nổi bật, đưa lên đầu feed, push ưu tiên, bắt buộc xác nhận đã đọc | MVP |
| FR-27 | Lọc và xem riêng danh sách thông báo quan trọng | MVP |

### 2.4 Quản lý tài liệu

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-30 | Upload, xem trước (PDF, Office, ảnh), tải về | MVP |
| FR-31 | Thư mục, tag, metadata | MVP |
| FR-32 | Lịch sử phiên bản, check-in/check-out | GĐ2 |
| FR-33 | Phân quyền theo file/thư mục, link chia sẻ có hạn | MVP |
| FR-34 | ~~Kết nối SharePoint/OneDrive/Google Drive~~ | Ngoài phạm vi (cloud) |

### 2.5 Nhắc lịch & sự kiện cho cộng đồng

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-40 | Tạo sự kiện: tiêu đề, mô tả, thời gian, địa điểm hoặc link họp, đính kèm | MVP |
| FR-41 | Lặp lại theo ngày/tuần/tháng hoặc tùy chỉnh | MVP |
| FR-42 | Chọn đối tượng: toàn community, kênh, vai trò hoặc từng người | MVP |
| FR-43 | Nhắc nhiều mốc (1 ngày, 1 giờ, 15 phút trước); người dùng tự đổi hoặc snooze | MVP |
| FR-44 | RSVP (Tham gia / Không / Có thể), nhắc lại người chưa phản hồi | MVP |
| FR-45 | Giới hạn số chỗ, danh sách chờ, điểm danh bằng QR | GĐ2 |
| FR-46 | Xem lịch theo ngày/tuần/tháng, lịch tổng cá nhân | MVP |
| FR-47 | Xuất file .ics để thêm vào lịch cá nhân; đồng bộ với lịch nội bộ | MVP (.ics), GĐ2 (đồng bộ nội bộ) |
| FR-48 | Sửa, dời, hủy sự kiện kèm thông báo tự động | MVP |

### 2.6 Tương tác

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-50 | Bình luận, reply theo thread, reaction, @mention | MVP |
| FR-51 | Khảo sát/poll | GĐ2 |
| FR-52 | Emoji trong bài và bình luận: bảng chọn emoji, gõ nhanh kiểu `:smile:`, reaction bằng nhiều loại emoji | MVP |
| FR-53 | Định dạng cơ bản trong bình luận (đậm, nghiêng, link, code) | MVP |
| FR-54 | Emoji riêng của tổ chức (custom emoji), GIF/sticker | GĐ2 |
| FR-55 | Người dùng tự đánh dấu/lưu bài quan trọng để xem lại (bookmark) | MVP |

### 2.7 Thông báo đẩy (Notification)

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-60 | Thông báo trong app (chuông, thông báo nổi), email; thông báo của trình duyệt cho bản web; toast của hệ điều hành cho app desktop | MVP |
| FR-61 | ~~Kênh bổ sung: SMS, Zalo, Teams~~ | Ngoài phạm vi (cloud), trừ khi có SMS gateway nội bộ |
| FR-62 | Người dùng tự chọn loại và kênh thông báo muốn nhận | MVP |

### 2.8 Tìm kiếm

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-70 | Tìm theo tiêu đề, nội dung bài, tên file | MVP |
| FR-71 | Full-text search trong nội dung file | GĐ2 |
| FR-72 | Lọc theo community, người đăng, ngày, tag | MVP |

### 2.9 Quản trị & tuân thủ

| Mã | Yêu cầu | Ưu tiên |
| --- | --- | --- |
| FR-80 | Kiểm duyệt nội dung, báo cáo vi phạm | MVP |
| FR-81 | Audit log: ai xem/sửa/xóa gì, khi nào | MVP |
| FR-82 | Chính sách lưu trữ và xóa dữ liệu | GĐ2 |
| FR-83 | Dashboard thống kê: lượt xem, tương tác, tỷ lệ RSVP | GĐ2 |
| FR-84 | Giới hạn tần suất gửi thông báo/lịch để tránh spam | MVP |

---

## 3. Yêu cầu phi chức năng

| Mã | Nhóm | Yêu cầu |
| --- | --- | --- |
| NFR-01 | Bảo mật | Mã hóa dữ liệu khi truyền (TLS) và khi lưu; quét virus file upload |
| NFR-02 | Hiệu năng | Số người dùng đồng thời, thời gian phản hồi và dung lượng file tối đa: **cần chốt con số** |
| NFR-03 | Gửi hàng loạt | Gửi thông báo, nhắc lịch cho hàng nghìn người không bị nghẽn; tự gửi lại khi lỗi; theo dõi được trạng thái gửi từng người |
| NFR-04 | Thời gian | Lưu giờ theo UTC, hiển thị theo múi giờ từng người |
| NFR-05 | Nền tảng | **Ưu tiên 1 – Web:** chạy trên Chrome, Edge, Firefox, Safari bản mới; dùng tốt trên màn hình máy tính và máy tính bảng. **Ưu tiên 2 – App desktop:** Windows 10/11 bắt buộc; macOS và Linux nếu không tốn thêm nhiều công. Mobile: giai đoạn sau |
| NFR-06 | Tích hợp | REST API, webhook cho hệ thống khác |
| NFR-07 | Ngôn ngữ | Hỗ trợ nhiều ngôn ngữ. MVP có tiếng Việt (mặc định) và tiếng Anh. Người dùng đổi ngôn ngữ trong app, áp dụng ngay không cần khởi động lại. Thêm ngôn ngữ mới chỉ cần thêm file bản dịch |
| NFR-08 | Khả năng truy cập | Đáp ứng chuẩn WCAG 2.1 mức AA |
| NFR-09 | Vận hành | Sao lưu định kỳ, giám sát, cảnh báo lỗi |
| NFR-10 | Triển khai | Tự host trên hạ tầng của tổ chức bằng container (Docker Desktop hoặc Podman); không dùng cloud service. Dữ liệu nằm hoàn toàn trong hạ tầng nội bộ |

---

## 4. Phạm vi MVP và giai đoạn sau

**MVP**

- Đăng nhập SSO, phân quyền theo vai trò và community
- Community, kênh, quản lý thành viên
- Đăng thông báo có định dạng, emoji, hẹn giờ, ghim, đánh dấu Quan trọng/Khẩn, xác nhận đã đọc
- Upload, xem trước, phân quyền tài liệu
- Sự kiện có lặp lại, nhắc nhiều mốc, RSVP, xuất .ics
- Bình luận, reaction emoji, bookmark, push và email, tìm kiếm cơ bản, audit log

**Giai đoạn 2**

- MFA, đồng bộ nhóm AD, duyệt bài trước khi đăng
- Phiên bản tài liệu, full-text search trong file
- Đồng bộ lịch nội bộ, giới hạn chỗ, điểm danh QR
- Poll, custom emoji/GIF, dashboard thống kê, chính sách lưu trữ

**Ngoài phạm vi** (cần dịch vụ cloud): kết nối SharePoint/OneDrive/Google Drive, đồng bộ Google Calendar/Outlook online, kênh SMS/Zalo/Teams

---

## 5. Câu hỏi mở

1. Tin **Khẩn** có được gửi cả khi người dùng đã tắt thông báo không?
2. Dự kiến tổng số người dùng và số người dùng đồng thời là bao nhiêu?
