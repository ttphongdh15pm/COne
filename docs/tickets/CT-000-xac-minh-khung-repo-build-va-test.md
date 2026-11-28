---
id: CT-000
title: "Xác minh khung repo build và test được"
epic: EP-00
type: Tech
priority: P0
points: 2
status: in-progress
depends_on: []
urs: []
spec: [TS-3, TS-18]
sprint: null
---

# CT-000 · Xác minh khung repo build và test được

## Mô tả

Khung repo được dựng khi chưa chạy được `dotnet` nên chưa qua build. Ticket đầu tiên: chạy thật, sửa cho xanh.

## Tiêu chí nghiệm thu

- [x] `dotnet restore`, `dotnet build`, `dotnet test` chạy thành công, không có warning
- [ ] Phiên bản package trong `Directory.Packages.props` là bản ổn định mới nhất tương thích .NET 10
- [ ] App desktop mở được cửa sổ chính
- [ ] `docker compose -f deploy/compose.yaml -f deploy/compose.dev.yaml config` và `up` chạy được; `podman compose` tương tự
- [x] CI trên GitHub Actions xanh

## Ghi chú thực hiện

Đã chạy được ở bước dựng khung: `docker compose config -q` (dev, prod). Chưa chạy được: `dotnet restore/build/test` (môi trường dựng khung không có .NET SDK và NuGet), chưa kéo image.
- 2026-11-28: **CI xanh** từ commit `e9995d0`, giữ xanh ở `2397fcb` (Linux, Windows, Compose + Trivy). Đã sửa:
  - Lỗi NuGet audit (NU1902/NU1903): ghim `System.Security.Cryptography.Pkcs` 10.0.13; nâng `Testcontainers.PostgreSql` 4.17.0 (kéo SSH.NET đã vá); `Microsoft.AspNetCore.OpenApi` 10.0.15 tự dùng `Microsoft.OpenApi` đã vá
  - Lệch phiên bản (NU1109): mọi package Microsoft lên 10.0.15, Npgsql EF 10.0.4
  - `CS0618`: dùng hàm dựng `PostgreSqlBuilder(image)`
  - Avalonia 11.3.23, CommunityToolkit.Mvvm 8.4.2; GitHub Actions checkout v7, setup-dotnet v6, upload-artifact v7
  - `scripts/ci-run.sh` in lỗi ra annotation để đọc được trên trang CI công khai
- Còn lại (cần máy thật): mở app desktop xem cửa sổ chính; `compose up` trên Docker Desktop và Podman; rà phiên bản các package test (xunit, Shouldly, NetArchTest, coverlet).

## Câu hỏi mở

_Không có._
