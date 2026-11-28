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

- [ ] `dotnet restore`, `dotnet build`, `dotnet test` chạy thành công, không có warning
- [ ] Phiên bản package trong `Directory.Packages.props` là bản ổn định mới nhất tương thích .NET 10
- [ ] App desktop mở được cửa sổ chính
- [ ] `docker compose -f deploy/compose.yaml -f deploy/compose.dev.yaml config` và `up` chạy được; `podman compose` tương tự
- [ ] CI trên GitHub Actions xanh

## Ghi chú thực hiện

Đã chạy được ở bước dựng khung: `docker compose config -q` (dev, prod). Chưa chạy được: `dotnet restore/build/test` (môi trường dựng khung không có .NET SDK và NuGet), chưa kéo image.

- 2026-11-28: CI chạy lần đầu trên GitHub Actions cho commit `e6cf0f1` và `a97462e`: **thất bại**. Chưa đọc được log lỗi từ môi trường dựng khung. Việc tiếp: đọc log job `Build and test (Linux)`, sửa phiên bản package và lỗi build.

## Câu hỏi mở

_Không có._
