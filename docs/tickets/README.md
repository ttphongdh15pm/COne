# Tickets

Mỗi ticket là một file `CT-<số>-<slug>.md`. **Trạng thái nằm trong frontmatter của từng file** (`status:`), không ghi ở bảng dưới đây để tránh lệch nhau.

## Quy ước

| Trường | Giá trị |
| --- | --- |
| `type` | `Story` (người dùng thấy được), `Tech` (kỹ thuật, hạ tầng), `NFR` (phi chức năng), `Non-tech` (BA, UX, pháp lý, đào tạo, vận hành) |
| `priority` | `P0` bắt buộc cho MVP · `P1` nên có trong MVP · `P2` giai đoạn 2 |
| `points` | Story point (1, 2, 3, 5, 8, 13). Ticket 8–13 điểm nên tách nhỏ khi bắt đầu |
| `status` | `todo` → `in-progress` → `review` → `done`; hoặc `blocked` (ghi lý do ở mục Câu hỏi mở) |
| `depends_on` | Ticket phải `done` trước khi bắt đầu |
| `urs` | Mã yêu cầu trong `docs/URS.md` |
| `spec` | Mục đặc tả trong `docs/TECH_SPEC.md` |
| `sprint` | Sprint đề xuất (2 tuần/sprint) |

Ticket `Non-tech` do con người thực hiện; Claude chỉ hỗ trợ soạn tài liệu, không tự đánh dấu `done`.

## Definition of Done (mọi ticket kỹ thuật)

- [ ] Mọi tiêu chí nghiệm thu được tick, mỗi tiêu chí có ít nhất một test chứng minh (hoặc ghi rõ cách kiểm tra thủ công)
- [ ] `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test` đều xanh, không có warning
- [ ] Test kiến trúc (`COne.Architecture.Tests`) xanh
- [ ] Kiểm tra phân quyền cho mọi API mới (không có quyền → 403)
- [ ] Ghi audit log cho thao tác tạo/sửa/xóa
- [ ] Chuỗi hiển thị có bản tiếng Việt và tiếng Anh
- [ ] Chạy được trên web (Chrome, Edge, Firefox, Safari); với tính năng có ở desktop: chạy được trên Windows 10/11
- [ ] Chạy được bằng `docker compose` và `podman compose`
- [ ] Cập nhật `docs/TECH_SPEC.md` / ADR nếu có quyết định kỹ thuật mới
- [ ] PR được review (subagent `code-reviewer` + người)

## Tổng quan epic

| Epic | Tên | Số ticket | Tổng điểm |
| --- | --- | --- | --- |
| EP-00 | Nền tảng & hạ tầng | 10 | 47 |
| EP-01 | Xác thực, phân quyền, web & app desktop | 8 | 47 |
| EP-02 | Community & kênh | 3 | 13 |
| EP-03 | Thông báo (Announcement) | 5 | 29 |
| EP-04 | Trình soạn thảo, định dạng & emoji | 3 | 16 |
| EP-05 | Tài liệu | 4 | 23 |
| EP-06 | Lịch & nhắc lịch | 6 | 37 |
| EP-07 | Tương tác | 3 | 13 |
| EP-08 | Notification | 3 | 18 |
| EP-09 | Tìm kiếm | 2 | 10 |
| EP-10 | Quản trị & tuân thủ | 4 | 18 |
| EP-11 | Phi chức năng (NFR) | 6 | 29 |
| EP-12 | Phi kỹ thuật | 9 | 31 |
| **Tổng** | | **66** | **331** |

## Danh sách ticket

| Mã | Tiêu đề | Epic | Loại | Ưu tiên | Điểm | Sprint |
| --- | --- | --- | --- | --- | --- | --- |
| [CT-000](CT-000-xac-minh-khung-repo-build-va-test.md) | Xác minh khung repo build và test được | EP-00 | Tech | P0 | 2 | None |
| [CT-001](CT-001-thiet-ke-kien-truc-tong-the-va.md) | Thiết kế kiến trúc tổng thể và chốt tech stack | EP-00 | Tech | P0 | 5 | None |
| [CT-002](CT-002-khoi-tao-repository-coding-convention-ci.md) | Khởi tạo repository, coding convention, CI | EP-00 | Tech | P0 | 3 | None |
| [CT-003](CT-003-moi-truong-dev-staging-production-va-cd.md) | Môi trường Dev / Staging / Production và CD | EP-00 | Tech | P0 | 5 | 1 |
| [CT-004](CT-004-thiet-ke-csdl-loi.md) | Thiết kế CSDL lõi | EP-00 | Tech | P0 | 5 | 1 |
| [CT-005](CT-005-dich-vu-luu-tru-file.md) | Dịch vụ lưu trữ file | EP-00 | Tech | P0 | 5 | 1 |
| [CT-006](CT-006-hang-doi-va-job-scheduler.md) | Hàng đợi và job scheduler | EP-00 | Tech | P0 | 5 | 1 |
| [CT-007](CT-007-logging-monitoring-canh-bao.md) | Logging, monitoring, cảnh báo | EP-00 | Tech | P0 | 5 | 1 |
| [CT-008](CT-008-sao-luu-va-khoi-phuc.md) | Sao lưu và khôi phục | EP-00 | Tech | P0 | 4 | 1 |
| [CT-009](CT-009-bo-compose-chay-duoc-tren-docker-va.md) | Bộ compose chạy được trên Docker và Podman | EP-00 | Tech | P0 | 8 | 1 |
| [CT-010](CT-010-dang-nhap-sso-qua-keycloak.md) | Đăng nhập SSO qua Keycloak | EP-01 | Story | P0 | 8 | 2 |
| [CT-011](CT-011-mo-hinh-phan-quyen-rbac-theo-community.md) | Mô hình phân quyền RBAC theo community/kênh | EP-01 | Tech | P0 | 8 | 2 |
| [CT-012](CT-012-ho-so-ca-nhan-ngon-ngu-mui.md) | Hồ sơ cá nhân, ngôn ngữ, múi giờ | EP-01 | Story | P1 | 3 | 7 |
| [CT-013](CT-013-trang-quan-tri-nguoi-dung-admin.md) | Trang quản trị người dùng (Admin) | EP-01 | Story | P1 | 2 | 7 |
| [CT-014](CT-014-khung-app-desktop-dang-nhap-dieu-huong.md) | Khung app desktop: đăng nhập, điều hướng, khay hệ thống | EP-01 | Story | P1 | 8 | 9 |
| [CT-015](CT-015-bo-cai-va-tu-cap-nhat-app.md) | Bộ cài và tự cập nhật app desktop | EP-01 | Tech | P1 | 5 | 9 |
| [CT-016](CT-016-khung-web-app-radzen-menu-doi-ngon-ngu.md) | Khung web app: layout Radzen, menu, đổi ngôn ngữ | EP-01 | Story | P0 | 5 | 2 |
| [CT-017](CT-017-dang-nhap-web-qua-keycloak-va-goi-api.md) | Đăng nhập web qua Keycloak và gọi Api | EP-01 | Story | P0 | 8 | 2 |
| [CT-020](CT-020-tao-va-cau-hinh-community.md) | Tạo và cấu hình community | EP-02 | Story | P0 | 5 | 2 |
| [CT-021](CT-021-kenh-trong-community.md) | Kênh trong community | EP-02 | Story | P0 | 3 | 2 |
| [CT-022](CT-022-quan-ly-thanh-vien.md) | Quản lý thành viên | EP-02 | Story | P0 | 5 | 2 |
| [CT-030](CT-030-soan-va-dang-thong-bao.md) | Soạn và đăng thông báo | EP-03 | Story | P0 | 8 | 3 |
| [CT-031](CT-031-hen-gio-dang-ghim-ngay-het-han.md) | Hẹn giờ đăng, ghim, ngày hết hạn | EP-03 | Story | P0 | 5 | 4 |
| [CT-032](CT-032-xac-nhan-da-doc-va-thong-ke.md) | Xác nhận đã đọc và thống kê người xem | EP-03 | Story | P0 | 5 | 4 |
| [CT-033](CT-033-danh-dau-thong-bao-quan-trong-khan.md) | Đánh dấu thông báo Quan trọng / Khẩn | EP-03 | Story | P0 | 8 | 4 |
| [CT-034](CT-034-loc-thong-bao-quan-trong.md) | Lọc thông báo quan trọng | EP-03 | Story | P1 | 3 | 7 |
| [CT-035](CT-035-feed-tong.md) | Feed tổng trên trang chủ | EP-03 | Story | P1 | 3 | 7 |
| [CT-040](CT-040-component-rich-text-editor-dung-chung.md) | Component rich text editor dùng chung | EP-04 | Tech | P0 | 8 | 3 |
| [CT-041](CT-041-emoji-picker-va-go-nhanh.md) | Emoji picker và gõ nhanh | EP-04 | Story | P0 | 5 | 3 |
| [CT-042](CT-042-dinh-dang-co-ban-trong-binh-luan.md) | Định dạng cơ bản trong bình luận | EP-04 | Story | P1 | 3 | 7 |
| [CT-050](CT-050-upload-xem-truoc-tai-ve-tai-lieu.md) | Upload, xem trước, tải về tài liệu | EP-05 | Story | P0 | 8 | 4 |
| [CT-051](CT-051-thu-muc-tag-metadata.md) | Thư mục, tag, metadata | EP-05 | Story | P0 | 5 | 5 |
| [CT-052](CT-052-phan-quyen-tai-lieu-va-link-chia.md) | Phân quyền tài liệu và link chia sẻ | EP-05 | Story | P0 | 5 | 5 |
| [CT-053](CT-053-dinh-kem-tai-lieu-tu-thu-vien.md) | Đính kèm tài liệu từ thư viện vào bài viết/sự kiện | EP-05 | Story | P1 | 5 | 7 |
| [CT-060](CT-060-tao-su-kien-cho-cong-dong.md) | Tạo sự kiện cho cộng đồng | EP-06 | Story | P0 | 5 | 5 |
| [CT-061](CT-061-su-kien-lap-lai.md) | Sự kiện lặp lại | EP-06 | Story | P0 | 8 | 5 |
| [CT-062](CT-062-co-che-nhac-lich-nhieu-moc.md) | Cơ chế nhắc lịch nhiều mốc | EP-06 | Story | P0 | 8 | 6 |
| [CT-063](CT-063-rsvp-va-nhac-nguoi-chua-phan-hoi.md) | RSVP và nhắc người chưa phản hồi | EP-06 | Story | P0 | 5 | 6 |
| [CT-064](CT-064-giao-dien-lich.md) | Giao diện lịch | EP-06 | Story | P0 | 8 | 6 |
| [CT-065](CT-065-sua-doi-huy-su-kien-va-xuat.md) | Sửa, dời, hủy sự kiện và xuất .ics | EP-06 | Story | P0 | 3 | 6 |
| [CT-070](CT-070-binh-luan-theo-thread-va-mention.md) | Bình luận theo thread và @mention | EP-07 | Story | P0 | 5 | 6 |
| [CT-071](CT-071-reaction-bang-emoji.md) | Reaction bằng emoji | EP-07 | Story | P0 | 3 | 6 |
| [CT-072](CT-072-bookmark-bai-quan-trong-ca-nhan.md) | Bookmark bài quan trọng cá nhân | EP-07 | Story | P1 | 5 | 7 |
| [CT-080](CT-080-notification-service-da-kenh.md) | Notification service đa kênh | EP-08 | Tech | P0 | 8 | 3 |
| [CT-081](CT-081-trung-tam-thong-bao-trong-app.md) | Trung tâm thông báo trong app | EP-08 | Story | P0 | 5 | 3 |
| [CT-082](CT-082-cai-dat-nhan-thong-bao-cua-nguoi.md) | Cài đặt nhận thông báo của người dùng | EP-08 | Story | P0 | 5 | 5 |
| [CT-090](CT-090-ha-tang-search-index.md) | Hạ tầng search index | EP-09 | Tech | P0 | 5 | 7 |
| [CT-091](CT-091-giao-dien-tim-kiem-va-bo-loc.md) | Giao diện tìm kiếm và bộ lọc | EP-09 | Story | P0 | 5 | 7 |
| [CT-100](CT-100-kiem-duyet-noi-dung-va-bao-cao.md) | Kiểm duyệt nội dung và báo cáo vi phạm | EP-10 | Story | P0 | 5 | 7 |
| [CT-101](CT-101-chot-so-lieu-tai-va-muc-tieu.md) | Chốt số liệu tải và mục tiêu hiệu năng | EP-11 | NFR | P0 | 2 | None |
| [CT-102](CT-102-audit-log.md) | Audit log | EP-10 | Tech | P0 | 5 | 2 |
| [CT-103](CT-103-gioi-han-tan-suat-gui-chong-spam.md) | Giới hạn tần suất gửi (chống spam) | EP-10 | Tech | P0 | 3 | 7 |
| [CT-104](CT-104-quet-virus-file-upload.md) | Quét virus file upload | EP-11 | NFR | P0 | 5 | 4 |
| [CT-105](CT-105-trang-cau-hinh-he-thong-admin.md) | Trang cấu hình hệ thống (Admin) | EP-10 | Story | P1 | 5 | 7 |
| [CT-106](CT-106-kiem-thu-bao-mat.md) | Kiểm thử bảo mật | EP-11 | NFR | P0 | 8 | 8 |
| [CT-107](CT-107-kiem-thu-tai.md) | Kiểm thử tải | EP-11 | NFR | P0 | 5 | 8 |
| [CT-108](CT-108-da-ngon-ngu-i18n.md) | Đa ngôn ngữ (i18n) | EP-11 | NFR | P0 | 3 | 1 |
| [CT-109](CT-109-kha-nang-truy-cap-wcag-2-1.md) | Khả năng truy cập (WCAG 2.1 AA) | EP-11 | NFR | P1 | 6 | 8 |
| [CT-120](CT-120-hoan-thien-urs-va-ma-tran-phan.md) | Hoàn thiện URS và ma trận phân quyền | EP-12 | Non-tech | P0 | 3 | None |
| [CT-121](CT-121-thiet-ke-ux-ui-va-design-system.md) | Thiết kế UX/UI và design system | EP-12 | Non-tech | P0 | 8 | None |
| [CT-122](CT-122-chinh-sach-quyen-rieng-tu-va-bao.md) | Chính sách quyền riêng tư và bảo vệ dữ liệu | EP-12 | Non-tech | P0 | 3 | None |
| [CT-123](CT-123-quy-dinh-noi-dung-cong-dong.md) | Quy định nội dung cộng đồng | EP-12 | Non-tech | P1 | 2 | 7 |
| [CT-124](CT-124-ke-hoach-kiem-thu-va-uat.md) | Kế hoạch kiểm thử và UAT | EP-12 | Non-tech | P0 | 5 | 8 |
| [CT-125](CT-125-tai-lieu-huong-dan-su-dung.md) | Tài liệu hướng dẫn sử dụng | EP-12 | Non-tech | P1 | 3 | 8 |
| [CT-126](CT-126-dao-tao-owner-moderator.md) | Đào tạo Owner/Moderator | EP-12 | Non-tech | P1 | 2 | 7 |
| [CT-127](CT-127-ke-hoach-trien-khai-va-truyen-thong.md) | Kế hoạch triển khai và truyền thông ra mắt | EP-12 | Non-tech | P0 | 3 | 8 |
| [CT-128](CT-128-quy-trinh-ho-tro-va-van-hanh.md) | Quy trình hỗ trợ và vận hành sau go-live | EP-12 | Non-tech | P1 | 2 | 8 |

## Thứ tự thực hiện đề xuất

| Sprint (2 tuần) | Trọng tâm | Ticket chính |
| --- | --- | --- |
| Sprint 0 | Chuẩn bị | CT-000, CT-001, CT-002, CT-101, CT-120, CT-121, CT-122 |
| Sprint 1 | Hạ tầng | CT-009, CT-003, CT-004, CT-005, CT-006, CT-007, CT-108 |
| Sprint 2 | Đăng nhập, web app, community | CT-010, CT-011, CT-016, CT-017, CT-020, CT-021, CT-022, CT-102 |
| Sprint 3 | Editor, thông báo | CT-040, CT-041, CT-030, CT-080, CT-081 |
| Sprint 4 | Thông báo nâng cao, tài liệu | CT-031, CT-032, CT-033, CT-050, CT-104 |
| Sprint 5 | Tài liệu, lịch | CT-051, CT-052, CT-060, CT-061, CT-082 |
| Sprint 6 | Nhắc lịch, tương tác | CT-062, CT-063, CT-064, CT-065, CT-070, CT-071 |
| Sprint 7 | Tìm kiếm, quản trị, hoàn thiện | CT-090, CT-091, CT-100, CT-103, các ticket P1 |
| Sprint 8 | Kiểm thử, ra mắt web | CT-106, CT-107, CT-109, CT-124, CT-125–CT-128 |
| Sprint 9 | App desktop (ưu tiên 2) | CT-014, CT-015 và phần desktop của các tính năng đã có trên web |

## Giai đoạn 2

Xem [backlog-phase2.md](backlog-phase2.md).
