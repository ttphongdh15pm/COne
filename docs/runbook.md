# Runbook vận hành COne

Tài liệu cho người vận hành máy chủ. Thiết kế chi tiết: `docs/TECH_SPEC.md`.

## 1. Kho file (SeaweedFS)

- Container `objectstore`, dữ liệu trong named volume `seaweed_data`. Không xóa volume này khi chưa sao lưu.
- Khóa truy cập S3 nằm ở `deploy/secrets/seaweedfs_s3.json` (tạo bởi `scripts/init-secrets.sh`). Không commit file này.
- Api tự tạo các bucket `cone-uploads`, `cone-previews`, `cone-quarantine` khi khởi động. Nếu log Api có cảnh báo
  "File storage is not ready yet", kiểm tra `docker compose ps objectstore` và log của container đó.
- Trình duyệt upload và tải file qua `https://<site>/cone-uploads/...` (Caddy chuyển tiếp). Nếu đổi `CONE_SITE_URL`
  thì phải khởi động lại Api để URL được ký theo địa chỉ mới.
- Đổi sang kho S3 khác (Garage, S3 nội bộ): đặt `Storage__ServiceUrl`, khóa truy cập, tên bucket, và route tương ứng trong Caddyfile. Không phải sửa code.

### Mã hóa dữ liệu khi lưu (at-rest)

COne không tự mã hóa file trong kho. Dữ liệu được bảo vệ bằng **mã hóa ổ đĩa của máy chủ**:

| Máy chủ | Cách làm |
| --- | --- |
| Linux (Podman/Docker) | Đặt thư mục dữ liệu của container engine (`/var/lib/containers` hoặc `/var/lib/docker`, hoặc thư mục chứa volume) trên phân vùng **LUKS** (`cryptsetup luksFormat`, mở khi khởi động bằng `/etc/crypttab`) |
| Windows (Docker Desktop / Podman Desktop) | Bật **BitLocker** cho ổ chứa dữ liệu WSL2 (mặc định ổ hệ thống, file `ext4.vhdx`) |
| macOS (Docker Desktop) | Bật **FileVault** |

Kiểm tra sau khi cài: `lsblk -f` (Linux, thấy `crypto_LUKS`), `manage-bde -status` (Windows), `fdesetup status` (macOS).
Ghi lại ai giữ khóa khôi phục. Cùng biện pháp này áp dụng cho volume PostgreSQL (`pg_data`) và bản sao lưu.

### Sao lưu

Theo bảng sao lưu ở TECH_SPEC (TS-15): sao chép volume `seaweed_data` sang ổ hoặc máy chủ thứ hai hằng ngày, giữ 30 ngày.

## 2. Job nền (Hangfire)

- Container `worker` chạy job; có thể chạy nhiều bản (`docker compose up -d --scale worker=2`), mỗi job chỉ một bản xử lý.
- Dashboard: `https://<site>/ops/jobs`, đăng nhập bằng tài khoản có realm role `cone-admin`. Ở đây xem job đang chờ, đang chạy, đã xong, bị lỗi, và bấm chạy lại job lỗi.
- Job lỗi sau 3 lần thử (1, 5, 15 phút) chuyển Failed và ghi log mức Error với EventId 6001. Cấu hình giám sát cảnh báo theo log này.
- **Cài đặt đã có từ trước CT-006:** Keycloak chỉ đọc `cone-realm.json` khi tạo realm lần đầu. Vào Keycloak Admin → realm `cone` → Clients → `cone-web` → Valid redirect URIs, thêm `https://<site>/ops/signin-oidc`.

## 3. Preview link trong bình luận (CT-042)

- Api tự mở link trong bình luận để lấy tiêu đề trang (thẻ `og:title` hoặc `<title>`), tối đa 256 KB, 5 giây, 3 lần chuyển hướng, chỉ cổng 80/443. Kết quả lưu tạm trong bộ nhớ Api (6 giờ nếu lấy được, 30 phút nếu không).
- **Trang Internet công khai**: luôn được lấy. Máy chủ Api cần ra được Internet trực tiếp; proxy HTTP **không** được dùng (proxy che mất địa chỉ thật nên không kiểm tra SSRF được). Không ra được Internet thì link vẫn bấm được, chỉ không có tiêu đề.
- **Địa chỉ nội bộ** (10.x, 172.16–31.x, 192.168.x, 100.64.x, IPv6 `fc00::/7`): chỉ lấy khi tên miền nằm trong `LINK_PREVIEW_INTERNAL_HOSTS` của `deploy/.env`, ví dụ `*.tma.com.vn,wiki`. `*.tma.com.vn` khớp `wiki.tma.com.vn` nhưng không khớp `tma.com.vn`.
- **Không bao giờ** gọi: localhost/loopback, `169.254.x` (metadata), multicast, `0.0.0.0`, kể cả khi tên miền nằm trong danh sách.
- Mỗi người tối đa 30 lần gọi/phút (`429` khi vượt). Tắt hẳn: đặt `LinkPreview__Enabled=false` cho service `api`.

