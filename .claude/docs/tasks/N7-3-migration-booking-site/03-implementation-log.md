# N7-3 — Migration tự động cho Booking và Site · Implementation Log

- **Người thực hiện:** Antigravity (model `gemini-4-hydrogen-medium`, qua MCP `use_antigravity`), Claude kiểm tra diff + build · **Ngày:** 2026-12-18 · **Vòng:** 1
- **Commit gốc:** `2fbf9cefca1cb9ad6f5f2e5dba914b5832638431` (nhánh `feature/N7-3-migration-booking-site`, cây làm việc sạch trước khi giao)

## 1. File đã tạo/sửa
| Đường dẫn | Tạo/Sửa | Tóm tắt |
|---|---|---|
| `SportsBooking/Booking/Booking.Api/Program.cs` | Sửa | `using CommonLibs.Migrations;` + `await app.RunDatabaseMigrationsAsync();` ngay sau `builder.Build()` |
| `SportsBooking/Booking/Booking.Api/Booking.Api.csproj` | Sửa | `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />` |
| `SportsBooking/Booking/Booking.Api/Migrations/V001__init_schema.sql` | Tạo | Từ `SQL/BaseBooking.sql`: bỏ `USE`, 6 `CREATE TABLE` bọc `IF OBJECT_ID(...) IS NULL`, index bọc `sys.indexes` |
| `Base/Site/Site.Api/Program.cs` | Sửa | `using` + `await app.RunDatabaseMigrationsAsync();` sau `builder.Build()` |
| `Base/Site/Site.Api/Site.Api.csproj` | Sửa | Thêm `ItemGroup` Content `Migrations\**` (Site chưa có `SQL\**`) |

## 2. Quyết định kỹ thuật
- Site không có file migration; `MigrationScriptLoader` trả rỗng khi thư mục không tồn tại (`MigrationScriptLoader.cs:20`) và runner log "no migrations found" (`DatabaseMigrationRunner.cs:72`). Vì vậy `bin/.../Migrations/` của Site không xuất hiện sau build, đúng dự kiến.
- V001 giữ nguyên tên bảng/cột/kiểu/constraint và thứ tự phụ thuộc khóa ngoại: FieldType → Field → PricingRule → Customer → RecurringGroup → Booking. Giữ cả comment gốc, kể cả hai khối "LƯU Ý VẬN HÀNH" về FunctionId.
- Các `GO` giữ ở cuối mỗi nhóm bảng/index. Trong các khối comment không có dòng `GO`.

## 3. Điểm lệch so với spec
Không có. Antigravity vẫn cảnh báo "Model 'gemini-4-hydrogen-medium' was not found in `agy models` output" dù `antigravity_models` có liệt kê model này (cảnh báo giống N7-2). Chưa rõ agy dùng đúng model hay model mặc định; kết quả không bị ảnh hưởng vì đã kiểm chứng độc lập (mục 4).

## 4. Kết quả build và kiểm chứng (Claude làm lại, không dựa lời tự báo cáo)
- `dotnet build BaseRepo.slnx`: ✅ 0 Error (nền trước khi giao: 0 Error; sau khi code: 0 Error, 958 Warning).
- `Booking.Api/bin/Debug/net10.0/Migrations/V001__init_schema.sql` (15.2K) có mặt → AC1 đạt.
- `git diff`: chỉ 4 file sửa đúng danh sách (+11 dòng) + thư mục `Booking.Api/Migrations/` mới; không đụng engine `CommonLibs`, `SQL/BaseBooking.sql`, `appsettings.json`.
- Đối chiếu V001 với `BaseBooking.sql` bằng cách đọc: 6 bảng, cột, DEFAULT, PK/UQ/FK/CHECK và 14 index khớp 1-1.
- Chưa chạy thật trên SQL Server → AC2–AC8 chưa verify (🔑). Người dùng yêu cầu chỉ test bằng build.

## 5. Việc cần chú ý cho Tester / Reviewer
- Chỉ xác nhận AC1 và đọc code; AC2–AC8 ghi là chưa verify.
- Reviewer xem kỹ: idempotent của V001 (đặc biệt trường hợp AC4: DB đã chạy tay `BaseBooking.sql`); `Program.cs` của Site/Booking chạy migration trước `Run()` và trước các middleware.
- Có 2 file crash `bash.exe.stackdump` chưa theo dõi (gốc repo và `.claude/docs/`) do môi trường tạo ra, không thuộc task, **không** commit.
