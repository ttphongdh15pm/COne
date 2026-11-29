---
id: CT-005
title: "Dịch vụ lưu trữ file"
epic: EP-00
type: Tech
priority: P0
points: 5
status: done
depends_on: [CT-003]
urs: [FR-30, NFR-01]
spec: [TS-9]
sprint: 1
---

# CT-005 · Dịch vụ lưu trữ file

## Tiêu chí nghiệm thu

- [x] Kho file S3 (SeaweedFS) chạy trong container, dữ liệu trên named volume
- [x] Code chỉ dùng API S3, đổi kho (Garage, S3 nội bộ khác) không phải sửa code
- [x] Upload trực tiếp lên kho qua pre-signed URL
- [x] Hỗ trợ upload nhiều phần (multipart) cho file lớn
- [x] Mã hóa at-rest ở tầng ổ đĩa máy chủ, ghi trong runbook
- [x] File chỉ tải được qua URL có thời hạn, đã kiểm quyền
- [x] Giới hạn dung lượng file cấu hình được (giá trị mặc định chờ chốt ở CT-101; hiện tạm 100 MB)

## Ghi chú thực hiện

**Thiết kế (2026-11-29)**

- Port `IFileStorage` (Application) với hiện thực `S3FileStorage` (Infrastructure) dùng `AWSSDK.S3` 4.1.2 chỉ làm client giao thức S3, path-style, tắt checksum mặc định của SDK mới để hợp với kho S3 tương thích. Không gọi dịch vụ AWS.
- Hai địa chỉ: `Storage:ServiceUrl` (Api gọi kho trong mạng container) và `Storage:PublicUrl` (= `CONE_SITE_URL`, để ký URL cho trình duyệt). Caddy chuyển `/cone-uploads/*`, `/cone-previews/*` sang SeaweedFS và giữ Host, nên chữ ký khớp, cùng origin (không cần CORS, đọc được `ETag`). `cone-quarantine` không mở ra ngoài.
- Khóa S3 đọc từ secret `seaweedfs_s3_config` (`Storage:CredentialsFile`). Api tự tạo bucket khi khởi động, thử lại khi kho chưa sẵn sàng.
- `UploadService`: kiểm tên, kích thước, đuôi bị chặn, loại file theo mục đích; ≤ 50 MB thì một URL PUT, lớn hơn thì multipart (phần 16 MB); "báo xong" đọc lại kích thước/loại trong kho, vượt giới hạn thì xóa. Key `{mục đích}/{community}/{user}/{id}{.đuôi}` nên kiểm được chủ sở hữu mà không lưu trạng thái.
- Route dùng chung `MapUploadRoutes(purpose, permission, completed)`; tính năng đầu tiên dùng nó là ảnh bìa community (CT-020).
- Giới hạn cấu hình bằng `Storage:Limits:*` (tạm: tối đa 100 MB/file, URL upload 15 phút, URL tải 5 phút); giá trị chính thức chốt ở CT-101.
- Web: module `wwwroot/js/cone-upload.js` upload thẳng từ trình duyệt (một lần hoặc từng phần).

**File chính**: `src/COne.Application/Files/*`, `src/COne.Infrastructure/Storage/*`, `src/COne.Api/Endpoints/UploadEndpoints.cs`, `src/COne.Api/Storage/*`,
`src/COne.Contracts/Files/UploadContracts.cs`, `src/COne.Web/wwwroot/js/cone-upload.js`, `deploy/compose.yaml`, `deploy/Caddyfile`, `docs/runbook.md`, TS-9.

**Kiểm tra**: CI xanh ở run 46205814531 (gồm 8 test `S3FileStorageTests` và 5 test `CommunityCoverTests` chạy với SeaweedFS thật). Mã hóa at-rest là việc cấu hình máy chủ, ghi trong `docs/runbook.md`; route qua Caddy cần kiểm tay với `compose up`.

**Test**: `UploadServiceTests`; `S3FileStorageTests` (Integration, SeaweedFS thật: upload/tải bằng pre-signed URL, sai Content-Type bị từ chối, URL hết hạn và URL không ký bị từ chối, multipart, hủy multipart, xóa); `CommunityCoverTests` (Integration, qua Api).

## Câu hỏi mở

- Giá trị chính thức của dung lượng tối đa và đuôi file bị chặn: chốt ở CT-101.
- Quét virus (ClamAV) và preview (Gotenberg) sau upload chạy bằng job nền: làm cùng CT-006 và ticket tài liệu.
