---
id: CT-002
title: "Khởi tạo repository, coding convention, CI"
epic: EP-00
type: Tech
priority: P0
points: 3
status: in-progress
depends_on: [CT-001]
urs: []
spec: [TS-18]
sprint: null
---

# CT-002 · Khởi tạo repository, coding convention, CI

## Tiêu chí nghiệm thu

- [x] Monorepo .NET: backend, worker, app desktop, test theo cấu trúc trong `CLAUDE.md`
- [ ] Lint, format, pre-commit hook
- [x] CI chạy build + test + quét bảo mật dependency mỗi pull request, trên GitHub Actions
- [x] CI build image container và quét lỗ hổng image (Trivy)
- [x] Branch strategy và quy tắc PR được ghi trong `CONTRIBUTING.md`

## Ghi chú thực hiện

Khung repo đã dựng sẵn (2026-11-28): solution `.slnx`, `Directory.Build.props`, `.editorconfig`, CI `.github/workflows/ci.yml`, `CONTRIBUTING` thay bằng `CLAUDE.md`. Còn lại: xác minh chạy thật trong CT-000, thêm quét SAST nếu cần.

- 2026-11-28: Dựng xong cấu trúc repo, `.editorconfig`, `Directory.Build.props` (warning là lỗi), CI `.github/workflows/ci.yml`, Dependabot (chặn nâng bản major). Quy tắc nhánh `Features/` · `Bugfixes/` · `Improvements/` và PR ghi trong `CLAUDE.md` thay cho `CONTRIBUTING.md`.
- 2026-11-28: CI xanh trên `main` (NuGet audit đóng vai trò quét dependency, Trivy quét image). Còn lại duy nhất: pre-commit hook.

## Câu hỏi mở

_Không có._
