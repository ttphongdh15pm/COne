---
id: CT-021
title: "Kênh trong community"
epic: EP-02
type: Story
priority: P0
points: 3
status: done
depends_on: [CT-020]
urs: [FR-11]
spec: [TS-6.3]
sprint: 2
---

# CT-021 · Kênh trong community

## Tiêu chí nghiệm thu

- [x] Mỗi community có sẵn kênh "Chung"
- [x] Owner/Moderator tạo, đổi tên, sắp xếp, lưu trữ kênh
- [x] Cấu hình quyền đăng bài theo kênh (chỉ Moderator hoặc mọi Member)

## Ghi chú thực hiện

**Kế hoạch và quyết định (2026-11-28)**

- Kênh mặc định lưu tên `General` (tạo cùng community ở CT-020), web hiển thị theo ngôn ngữ ("Chung" / "General"). Đổi tên kênh mặc định thì hiện đúng tên mới.
- Domain `Channel`: `Rename`, `MoveTo`, `Archive` (không cho với kênh mặc định), `Restore`.
- Tên kênh không trùng trong một community, so sánh không phân biệt hoa thường, tính cả kênh đã lưu trữ (index DB gồm mọi kênh). Trùng trả `409`.
- Sắp xếp: `PUT .../channels/order` nhận đủ danh sách id theo thứ tự mới; thiếu hoặc lặp trả `400`.
- Quyền: xem danh sách kênh cần `ReadPosts` (thành viên); thay đổi cần `ManageChannels` (Owner, Moderator). Kênh khác community trả `404` (filter kiểm `channelId`).
- Quyền đăng theo kênh: cờ `MembersCanPost` (bật: mọi Member; tắt: chỉ Moderator/Owner). Matrix CT-011 đã dùng cờ này; endpoint đăng bài làm ở CT-030.
- Web: danh sách kênh ở trang community (cho thành viên), trang `/communities/{id}/channels` để quản lý (thêm, đổi tên, bật/tắt quyền đăng, lên/xuống, lưu trữ/khôi phục).

**File chính**: `src/COne.Domain/Communities/Channel.cs`; `src/COne.Application/Communities/ChannelService.cs`, `IChannelRepository.cs`;
`src/COne.Infrastructure/Persistence/Repositories/ChannelRepository.cs`; `src/COne.Api/Endpoints/ChannelEndpoints.cs`;
`src/COne.Contracts/Communities/ChannelContracts.cs`; `src/COne.Web/Components/Pages/Communities/ChannelManager.razor`, `CommunityDetail.razor`,
`src/COne.Web/Components/Communities/ChannelList.razor`, `ChannelLabels.cs`; bản dịch.

**Kiểm tra**: CI xanh ở run 46152449749 (commit `feat(CT-021)`): 5 test tích hợp `ChannelEndpointTests` với PostgreSQL thật, 9 test bUnit `ChannelPagesTests`.

**Test**: `ChannelTests`, `ChannelServiceTests`, `ChannelEndpointTests` (Integration), `ChannelPagesTests` (bUnit).

## Câu hỏi mở

- Chặn đăng bài vào kênh đã lưu trữ: làm cùng endpoint đăng bài ở CT-030.
