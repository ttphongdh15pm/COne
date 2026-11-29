---
id: CT-020
title: "Tạo và cấu hình community"
epic: EP-02
type: Story
priority: P0
points: 5
status: done
depends_on: [CT-011]
urs: [FR-10]
spec: [TS-6.3]
sprint: 2
---

# CT-020 · Tạo và cấu hình community

## Mô tả

Là Owner, tôi muốn tạo community với chế độ hiển thị phù hợp để gom đúng người.

## Tiêu chí nghiệm thu

- [x] Nhập tên, mô tả, ảnh bìa, chế độ: Công khai / Riêng tư / Chỉ mời (ảnh bìa: PNG/JPEG/WebP/GIF, tối đa 5 MB, upload thẳng lên kho qua CT-005)
- [x] Công khai: ai cũng thấy và tự tham gia; Riêng tư: thấy tên, phải xin vào; Chỉ mời: không hiển thị trong danh mục
- [x] Người tạo tự động là Owner
- [x] Owner sửa thông tin, lưu trữ (archive) community
- [x] Ai cũng được tạo community; người dùng thường tối đa 5 community đang hoạt động (cấu hình `Communities:MaxPerUser`), Admin hệ thống không giới hạn (quyết định của người dùng 2026-11-28)

## Ghi chú thực hiện

**Kế hoạch và quyết định (2026-11-28)**

- Domain: `Slug` (bỏ dấu, `đ` → `d`, chữ thường, nối bằng `-`, trùng thì thêm `-2`, `-3`...), `Community.Update/Archive/Restore`.
- Application: `CommunityService` (tạo, sửa, lưu trữ/khôi phục, tự tham gia, danh mục) và port `ICommunityRepository`.
  Tạo community thì người tạo thành Owner và có kênh mặc định "General".
- Giới hạn: chỉ đếm community **chưa lưu trữ** do người đó tạo; vượt giới hạn trả `409 Conflict`.
- Danh mục: Công khai và Riêng tư hiện cho mọi người; Chỉ mời chỉ hiện với thành viên; community đã lưu trữ chỉ hiện với thành viên. Admin thấy tất cả.
- Không tham gia được community đã lưu trữ.
- Api: `GET/POST /api/communities` (filter `RequireCurrentUser`), `GET/PUT /api/communities/{id}`, `POST .../archive`, `.../restore`, `.../join`, mỗi route có `.RequireCommunityPermission(...)`.
- Web: `/communities` (của tôi + khám phá), `/communities/new`, `/communities/{id}`, `/communities/{id}/settings`.
- **Ảnh bìa** để sau, làm cùng kho file CT-005.

**File chính**: `src/COne.Domain/Communities/Slug.cs`, `Community.cs`; `src/COne.Application/Communities/*`;
`src/COne.Infrastructure/Persistence/Repositories/CommunityRepository.cs`; `src/COne.Api/Endpoints/CommunityEndpoints.cs`,
`Authorization/CurrentUserFilter.cs`; `src/COne.Contracts/Communities/CommunityContracts.cs`; `src/COne.Web/Components/Pages/Communities/*`,
`Components/Communities/*`, `Api/ConeApiClient.cs`, `Api/ApiResult.cs`; bản dịch.

**Kiểm tra**: CI xanh ở run 46149991100 (commit sau e38cfd4): 9 test tích hợp `CommunityEndpointTests` với PostgreSQL thật, 11 test bUnit `CommunityPagesTests`.

**Test**: `SlugTests`, `CommunityTests`, `CommunityServiceTests`, `CommunityEndpointTests` (Integration), `CommunityPagesTests` (bUnit).

## Câu hỏi mở

_Không có._ (Ảnh bìa xong 2026-11-29 cùng CT-005: `CommunityCoverTests`, `CoverImageUploadTests`; ảnh mới thay ảnh cũ và xóa file cũ.)
