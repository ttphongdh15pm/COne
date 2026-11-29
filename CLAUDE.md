# CLAUDE.md

Repo này được phát triển **chủ yếu bằng Claude Code**. File này là luật làm việc: đọc hết trước khi sửa code.

## Dự án

**COne**: app quản lý thông báo, tài liệu và nhắc lịch cho từng cộng đồng (giống MS Teams Community). Tên sản phẩm và tiền tố namespace là `COne`; "community" là khái niệm nghiệp vụ (cộng đồng), không phải tên sản phẩm.

- Backend: **.NET 10**, ASP.NET Core, EF Core + PostgreSQL
- Client: **(1) Web: Blazor + Radzen, làm trước**; (2) app desktop Avalonia UI (ưu tiên Windows), làm sau (ADR-0005); chưa có mobile
- Triển khai: **tự host bằng container** (Docker hoặc Podman), **không dùng cloud service**
- Mã nguồn và CI: GitHub, GitHub Actions

## Nguồn sự thật

| Câu hỏi | Tài liệu | Ai được sửa |
| --- | --- | --- |
| Cần làm **cái gì**? | `docs/URS.md` | Chỉ người dùng. Claude không tự sửa |
| Làm **thế nào**? | `docs/TECH_SPEC.md` (mục `TS-x`), `docs/adr/` | Claude sửa khi có quyết định kỹ thuật mới, ghi rõ trong PR |
| Làm **gì tiếp**? | `docs/tickets/CT-*.md` | Claude cập nhật `status`, tick tiêu chí, ghi "Ghi chú thực hiện" |
| Hạ tầng chạy thế nào? | `deploy/compose*.yaml` | File trong repo là chuẩn nếu lệch với spec |

**Khi các tài liệu mâu thuẫn nhau, hoặc ticket thiếu thông tin để làm đúng: dừng lại, ghi vào mục "Câu hỏi mở" của ticket, chuyển `status: blocked` và hỏi người dùng.** Không tự đoán yêu cầu nghiệp vụ.

## Lệnh

```bash
# Build, format, test (chạy từ thư mục gốc)
dotnet restore
dotnet build
dotnet format --verify-no-changes           # CI chạy lệnh này; sửa lỗi bằng: dotnet format
dotnet test --filter "Category!=Integration"  # nhanh, không cần Docker
dotnet test                                    # đầy đủ, cần Docker/Podman cho Testcontainers

# Chạy local
dotnet run --project src/COne.Api        # http://localhost:5080
dotnet run --project src/COne.Web        # http://localhost:5090
dotnet run --project src/COne.Desktop

# Stack container (chạy trong deploy/). Lần đầu: ../scripts/init-secrets.sh (hoặc .ps1 trên Windows)
docker compose -f compose.yaml -f compose.dev.yaml up -d
podman compose -f compose.yaml -f compose.dev.yaml up -d
docker compose -f compose.yaml -f compose.dev.yaml config -q   # kiểm tra file compose

# EF Core migration (tên PascalCase, EF tự thêm tiền tố thời gian; ví dụ AddBookmarks)
dotnet ef migrations add <Name> --project src/COne.Infrastructure --startup-project src/COne.Api --output-dir Persistence/Migrations
# Không có .NET SDK local: ghi tên vào .github/requests/ef-migration.txt rồi push lên main;
# workflow "EF migration" sinh migration và tự commit (sau đó git pull).
```

## Cấu trúc và quy tắc phụ thuộc

```
src/
  COne.Domain/          Entity, value object, quy tắc nghiệp vụ. Không phụ thuộc gì.
  COne.Application/     Use case, interface (port). Chỉ phụ thuộc Domain.
  COne.Infrastructure/  EF Core, kho S3, search, email... Hiện thực port của Application.
  COne.Contracts/       DTO dùng chung giữa Api, Web và Desktop. Không phụ thuộc gì.
  COne.Localization/    Bản dịch dùng chung (Strings.resx, Strings.vi.resx). Không phụ thuộc gì.
  COne.Api/             ASP.NET Core: endpoint, SignalR hub, auth.
  COne.Worker/          Job nền (Hangfire, CT-006).
  COne.Web/             Blazor Web App + Radzen (ưu tiên 1). Chỉ nói chuyện với Api qua HTTP + Contracts.
  COne.Desktop/         Avalonia (ưu tiên 2). Chỉ nói chuyện với server qua HTTP/SignalR + Contracts.
tests/
  COne.Domain.Tests/          Unit test cho Domain
  COne.Architecture.Tests/    Kiểm tra quy tắc phụ thuộc ở trên (NetArchTest)
  COne.Api.IntegrationTests/  WebApplicationFactory + Testcontainers (PostgreSQL thật)
  COne.Web.Tests/             Component test (bUnit) + test HTTP (WebApplicationFactory)
  COne.Localization.Tests/    Chặn thiếu bản dịch
  COne.Desktop.Tests/         ViewModel test + UI test headless (Avalonia.Headless.XUnit)
deploy/   compose, Caddyfile, script khởi tạo DB
docs/     URS, spec, ADR, ticket
```

`COne.Architecture.Tests` chặn vi phạm quy tắc phụ thuộc. **Không sửa hay xóa rule để test qua; sửa thiết kế.**

## Quy trình làm một ticket

Dùng `/implement CT-xxx`. Các bước:

1. **Đọc** file ticket, các mục `spec` và `urs` nó dẫn chiếu, và code liên quan.
2. **Kiểm tra** mọi ticket trong `depends_on` đã `done`. Chưa xong thì dừng và báo.
3. **Tạo nhánh** từ `main` theo quy tắc ở mục "Git và PR". Đặt `status: in-progress`.
4. **Lập kế hoạch** ngắn (file sẽ sửa, test sẽ viết, rủi ro), ghi vào mục "Ghi chú thực hiện". Ticket 8 điểm trở lên: đề xuất cách chia nhỏ trước.
5. **Viết test trước** từ tiêu chí nghiệm thu: mỗi tiêu chí có ít nhất một test, hoặc ghi rõ vì sao chỉ kiểm tra thủ công được.
6. **Viết code** đến khi test xanh. Thay đổi nhỏ, từng bước.
7. **Kiểm tra**: `dotnet format`, `dotnet build` (0 warning), `dotnet test`. Đổi `deploy/` thì chạy thêm `compose config -q`.
8. **Tự review** bằng subagent `code-reviewer`, rồi `acceptance-checker`. Sửa hết lỗi mức Blocker/Major.
9. **Cập nhật tài liệu**: tick tiêu chí đã đạt, `status: review`, ghi file đã đổi. Có quyết định kỹ thuật mới thì cập nhật `TECH_SPEC.md` hoặc thêm ADR (`/adr`).
10. **Commit và mở PR** (xem bên dưới). Người dùng merge xong mới đổi `status: done`.

## Quy ước code

**Chung**
- Code, tên biến, comment, dữ liệu test, commit message: **chỉ tiếng Anh, không dùng tiếng Việt**. Tài liệu trong `docs/`: tiếng Việt.
- Chữ hiển thị cho người dùng: **chỉ nằm trong file bản dịch** (`src/COne.Localization/Resources/Strings.resx` tiếng Anh, `Strings.vi.resx` tiếng Việt), dùng chung cho web và desktop. Mọi khóa mới phải có ở tất cả file, nếu thiếu thì `COne.Localization.Tests` sẽ đỏ. Xem TS-22.
- Nullable bật, warning là lỗi. Không dùng `#pragma warning disable` hay `!` (null-forgiving) để lấp lỗi, trừ khi có comment giải thích.
- File-scoped namespace, `_camelCase` cho field private, `PascalCase` cho static readonly và const.
- Mọi hàm I/O là `async` và nhận `CancellationToken`.
- **Thời gian**: inject `TimeProvider`, không gọi `DateTime.Now`/`UtcNow`. Lưu UTC (`timestamptz`), đổi múi giờ ở client.
- Id: `Guid.CreateVersion7()` (đã có sẵn trong `Entity`).
- Log: dùng `[LoggerMessage]` (source generator). Không log token, mật khẩu, nội dung file.
- Package mới: thêm version vào `Directory.Packages.props`, ghi lý do trong PR. Ưu tiên thư viện mã nguồn mở có người bảo trì.

**Domain**
- Entity có setter `private`, tạo qua factory method kiểm tra bất biến. Quy tắc nghiệp vụ ghi mã URS trong comment (ví dụ `// FR-26`).

**Api**
- Mỗi tính năng một file `Endpoints/<Feature>Endpoints.cs` với `Map<Feature>Endpoints()` và `MapGroup`, theo mẫu `MetaEndpoints`.
- Lỗi trả `ProblemDetails`. Mọi endpoint phải có authorization rõ ràng; `AllowAnonymous` chỉ cho health/meta.
- Endpoint trong một community: route có `{communityId:guid}` và gắn `.RequireCommunityPermission(CommunityPermission.X)`; lấy người dùng bằng `HttpContext.GetCurrentUser()`. Không tự kiểm vai trò trong handler (TS-6.3).
- Request/response là record trong `COne.Contracts`.

**Dữ liệu**
- Cấu hình EF bằng `IEntityTypeConfiguration<T>` trong `Infrastructure/Persistence/Configurations`. Tên bảng/cột `snake_case`.
- **Không sửa migration đã merge vào `main`**; tạo migration mới.
- Soft delete (`deleted_at`) cho post, document, event, comment (TS-7.2).

**Web** (TS-23)
- Dùng component Radzen trước khi tự viết; chỉnh giao diện bằng class `rz-*` và biến theme.
- Component chỉ lo hiển thị; logic nghiệp vụ ở Api. Gọi Api qua typed `HttpClient` + DTO trong `COne.Contracts`.
- Chữ hiển thị: `@T["Khoa"]`. Mỗi component hay trang mới có test bUnit.

**Desktop** (làm sau web)
- MVVM với CommunityToolkit.Mvvm. ViewModel không tham chiếu `Avalonia.Controls` (có test kiến trúc chặn).
- Dùng compiled binding: mọi view khai báo `x:DataType`.
- Code-behind chỉ có `InitializeComponent` và xử lý thuần giao diện (focus, animation).
- Chữ trong XAML dùng `{l:Tr Khoa}`; ViewModel dùng `Localizer["Khoa"]` và nghe `CultureChanged`. Không viết chữ hiển thị thẳng trong code.
- Mỗi màn hình mới có ít nhất một test headless (`[AvaloniaFact]`).

**Test**
- Tên test: `Method_or_behavior_condition_result`, dùng Shouldly.
- Test cần Docker gắn `[Trait("Category", "Integration")]`.
- Không xóa, bỏ qua (`Skip`) hay nới lỏng test để qua build.

## Git và PR

- Tên nhánh: `<Loại>/CT-xxx-<slug-ngan>`, ví dụ `Features/CT-030-announcement-composer`. Loại là một trong ba:

  | Loại | Dùng khi |
  | --- | --- |
  | `Features/` | Thêm tính năng mới cho người dùng (thường là ticket `type: Story`) |
  | `Bugfixes/` | Sửa lỗi |
  | `Improvements/` | Cải tiến không thêm tính năng: kỹ thuật, hạ tầng, hiệu năng, refactor, CI, tài liệu (thường là `Tech`, `NFR`) |

  Viết hoa đúng như bảng (`Features`, không phải `features`): Windows và macOS không phân biệt hoa thường, hai cách viết sẽ đụng nhau. `<slug-ngan>` là chữ thường, nối bằng `-`. Sửa lỗi không có ticket: `Bugfixes/<slug-ngan>`, và nêu lỗi trong mô tả PR.
- Không commit thẳng vào `main`, không `push --force` lên `main`.
- Commit theo Conventional Commits, có mã ticket: `feat(CT-030): add announcement composer`.
- PR: tiêu đề `CT-xxx: <tiêu đề ticket>`, điền đủ `.github/pull_request_template.md`.
- Mỗi PR chỉ làm một ticket. Thấy việc khác cần làm thì ghi vào mục "Câu hỏi mở" hoặc đề xuất ticket mới, không làm luôn.

## Không bao giờ

- Thêm dịch vụ hoặc SDK cloud (Azure, AWS, Google, Firebase, SaaS...). Client giao thức chuẩn trỏ vào dịch vụ nội bộ thì được (xem ADR-0001).
- Commit secret, file trong `deploy/secrets/`, `deploy/.env`, chứng thư.
- Tắt analyzer, test kiến trúc, hay sửa `Directory.Build.props` để lấp lỗi.
- Sửa `docs/URS.md`.
- Đánh dấu ticket `Non-tech` là `done` (con người làm).
- Chạy lệnh xóa dữ liệu (`docker volume rm`, `DROP DATABASE`...) khi chưa được người dùng đồng ý.

## Trạng thái hiện tại

Cập nhật 2026-11-28:

- **Ưu tiên: web trước, desktop sau** (ADR-0005). Ticket desktop CT-014, CT-015 chuyển xuống sprint 9.
- CSDL lõi (CT-004) và migration `InitialSchema` đã có; còn chờ người dùng duyệt ERD (TS-7.1b).
- Đa ngôn ngữ: dùng chung `COne.Localization`; web đổi ngôn ngữ qua cookie, desktop đổi ngay khi đang chạy.
- Xong: CT-005 (kho file S3), CT-006 (job nền Hangfire), CT-011 (phân quyền), CT-020 (community), CT-021 (kênh), CT-022 (thành viên), CT-030 (soạn và đăng thông báo), CT-031 (hẹn giờ, ghim, hết hạn), CT-032 (xác nhận đã đọc, thống kê), CT-033 (Quan trọng/Khẩn; toast chuyển sang CT-080), CT-034 (lọc Quan trọng, badge chưa đọc; feed tổng tách thành CT-035), CT-041 (emoji picker, `:ten:`, font emoji đóng gói; còn kiểm tay trên trình duyệt), CT-042 (định dạng bình luận, tự nhận link, preview tiêu đề có chặn SSRF), CT-070 (bình luận theo thread, @mention, tắt bình luận, realtime). Gần xong: CT-040 (editor; còn kiểm tay phím tắt). Đang làm dở: CT-000, CT-001, CT-002, CT-004 (duyệt ERD), CT-009, CT-010, CT-016, CT-017, CT-108 (phần lớn chỉ còn kiểm tra tay với `compose up`).
- Đọc kết quả CI: lỗi được `scripts/ci-run.sh` in ra annotation trên trang run.
