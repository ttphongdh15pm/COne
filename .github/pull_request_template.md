## Ticket

CT-xxx · <tiêu đề> — `docs/tickets/CT-xxx-....md`

## Đã làm

-

## Tiêu chí nghiệm thu

| # | Tiêu chí | Kết quả | Bằng chứng |
| --- | --- | --- | --- |
| 1 | | PASS / MANUAL | test hoặc các bước kiểm tra |

## Quyết định kỹ thuật

Không có / Đã cập nhật `TECH_SPEC.md` mục TS-x / ADR-NNNN

## Kiểm tra

- [ ] `dotnet format --verify-no-changes`
- [ ] `dotnet build` không warning
- [ ] `dotnet test` (ghi rõ nếu bỏ qua test Integration)
- [ ] `compose config -q` (nếu đổi `deploy/`)
- [ ] Subagent `code-reviewer`: APPROVE
- [ ] Subagent `acceptance-checker`: mọi tiêu chí PASS hoặc MANUAL có lý do
- [ ] Không thêm dịch vụ cloud, không commit secret
- [ ] Ticket đã cập nhật `status: review` và "Ghi chú thực hiện"
