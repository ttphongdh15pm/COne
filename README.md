# COne

**COne** là app quản lý thông báo, tài liệu và nhắc lịch cho từng cộng đồng (community), tương tự MS Teams Community.

- **Backend:** .NET 10 (ASP.NET Core, EF Core, PostgreSQL)
- **Client:** app desktop Avalonia UI, ưu tiên Windows
- **Triển khai:** tự host bằng container trên Docker hoặc Podman, không dùng cloud service

Repo được thiết kế để phát triển bằng **Claude Code**: luật làm việc nằm trong [`CLAUDE.md`](CLAUDE.md), yêu cầu và kế hoạch nằm trong [`docs/`](docs/).

## Tài liệu

| Tài liệu | Nội dung |
| --- | --- |
| [`docs/URS.md`](docs/URS.md) | Yêu cầu nghiệp vụ |
| [`docs/TECH_SPEC.md`](docs/TECH_SPEC.md) | Đặc tả kỹ thuật |
| [`docs/adr/`](docs/adr/) | Các quyết định kiến trúc |
| [`docs/tickets/`](docs/tickets/README.md) | Ticket, mỗi ticket một file, trạng thái trong frontmatter |

## Cần cài

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Docker Desktop **hoặc** Podman / Podman Desktop
- Git, [GitHub CLI](https://cli.github.com/) (`gh`)
- [Claude Code](https://docs.claude.com/en/docs/claude-code/overview)

## Chạy lần đầu

```bash
# 1. Tạo secret cho môi trường local (Windows: .\scripts\init-secrets.ps1)
./scripts/init-secrets.sh

# 2. Dựng stack container
cd deploy
docker compose -f compose.yaml -f compose.dev.yaml up -d      # hoặc: podman compose ...
cd ..

# 3. Build, test, chạy
dotnet build
dotnet test
dotnet run --project src/COne.Api
dotnet run --project src/COne.Desktop
```

Mailpit (email thử nghiệm): http://localhost:8025 · Keycloak: https://localhost:8443/auth

## Làm việc với Claude Code

```bash
claude                      # mở Claude Code ở thư mục gốc repo
```

| Lệnh | Việc làm |
| --- | --- |
| `/next-ticket` | Gợi ý ticket nên làm tiếp (dựa vào `depends_on`, sprint, ưu tiên) |
| `/implement CT-000` | Làm trọn một ticket: nhánh, test, code, review, cập nhật ticket, PR |
| `/review` | Review nhánh hiện tại bằng subagent `code-reviewer` |
| `/adr <tiêu đề>` | Ghi một quyết định kiến trúc |
| `/new-ticket <mô tả>` | Soạn ticket mới |

**Bắt đầu bằng `/implement CT-000`**: khung repo được dựng khi chưa chạy được `dotnet`, nên ticket này chạy build và test thật lần đầu rồi sửa cho xanh.

### Các lớp bảo vệ cho code do AI viết

- `TreatWarningsAsErrors` + analyzer + `dotnet format --verify-no-changes` trong CI
- Test kiến trúc (`COne.Architecture.Tests`) chặn vi phạm phân lớp
- Test giao diện headless cho app desktop, chạy được trong CI
- Hai subagent kiểm tra độc lập: `code-reviewer` và `acceptance-checker`
- `.claude/settings.json`: tự cho phép lệnh build/test, hỏi trước khi push/tạo PR/thêm package/sửa URS, cấm force push, cấm đọc secret, cấm xóa volume
- Nên bật **branch protection** cho `main` trên GitHub: bắt buộc PR, CI xanh, ít nhất 1 người duyệt
