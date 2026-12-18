# N7-3 — Migration tự động cho Booking và Site · Bàn giao

- **Ngày:** 2026-12-19 · **Trạng thái:** 🟡 một phần (code + build + review xong; **chưa chạy thật trên SQL Server**) · **Sprint:** —

## 1. Tóm tắt
Hai service `Booking` và `Site` giờ tự chạy migration khi khởi động, dùng engine của N7-1 (`CommonLibs/Migrations`). `Booking` tự tạo DB `Booking` nếu chưa có và tạo đủ 6 bảng bằng `V001__init_schema.sql`, nên không còn phải chạy tay `BaseBooking.sql`. `Site` được nối vào cơ chế nhưng **chưa có file migration nào**: bảng Site hiện nằm trong `V001` của Gateway, nên Site chỉ tạo DB `BaseRepo` + `SchemaMigration` nếu thiếu rồi log "no migrations". Task này cũng là chỗ để verify tình huống Gateway và Site cùng DB `BaseRepo` khởi động đồng thời (AC7, chưa chạy).

Thuật ngữ: **migration** = một file `V###__slug.sql` chạy đúng một lần, ghi vào bảng `SchemaMigration`; **idempotent** = chạy lại không lỗi, không nhân đôi dữ liệu; **baseline** = V001 mô tả schema ban đầu, không sửa bảng đã tồn tại nhưng lệch schema.

## 2. Giải thích luồng xử lý
Điểm vào của Booking: `SportsBooking/Booking/Booking.Api/Program.cs:69` gọi `await app.RunDatabaseMigrationsAsync();` ngay sau `var app = builder.Build();` (dòng 67), trước `UseDynamicLogging`, middleware và `app.Run()` (dòng 92). Site tương tự: `Base/Site/Site.Api/Program.cs:87` (sau `Build()` dòng 85, trước `Run()` dòng 119).

```
Booking.Api/Program.cs:69 → RunDatabaseMigrationsAsync (CommonLibs, N7-1)
   ▼
DatabaseMigrationRunner: tạo DB Booking nếu thiếu → khóa sp_getapplock → bảng SchemaMigration
   → Migrations/V001__init_schema.sql (chưa có trong lịch sử → 1 transaction)
   → ghi 1 dòng SchemaMigration (Service = Booking, Version = 1) → nhả khóa → app.Run()

Site.Api/Program.cs:87 → RunDatabaseMigrationsAsync
   → tạo DB BaseRepo nếu thiếu (dùng chung khóa sp_getapplock với Gateway) → SchemaMigration
   → thư mục Migrations không tồn tại → MigrationScriptLoader.cs:20 trả rỗng
   → DatabaseMigrationRunner.cs:72 log "no migrations found" → app.Run()
```

- **V001 của Booking** (`Migrations/V001__init_schema.sql`): sao từ `SQL/BaseBooking.sql`, bỏ `USE`. Mỗi `CREATE TABLE` đứng sau `IF OBJECT_ID(N'dbo.X', N'U') IS NULL` (bỏ qua cả khối, gồm cả constraint inline, nếu bảng đã có); mỗi index có guard riêng theo `sys.indexes`. Thứ tự theo khóa ngoại: `FieldType` → `Field` → `PricingRule` → `Customer` → `RecurringGroup` → `Booking`. Gồm cả CHECK `CK_Booking_CustomerOrGuest` và index chống trùng lịch `IX_Booking_FieldId_BookingDate`.
- **csproj:** Booking thêm 1 dòng vào `ItemGroup` đã có; Site thêm `ItemGroup` mới (Site chưa có `SQL\**`): `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />`. File `.sql` không tự được chép ra `bin/`, nên phải khai.
- **Site không có file nào** nên `bin/.../Migrations/` của Site không xuất hiện sau build; đây là đúng dự kiến, loader chịu được thư mục thiếu.
- Chỗ chạm DB: master (tạo DB), `dbo.SchemaMigration`, 6 bảng Booking. Không có validate đầu vào hay kiểm tra quyền (bước khởi động). Xử lý lỗi do engine N7-1: `AppException` mã `[Migration_Runner_*]`, lỗi thì service không lên (fail-fast).

## 3. File đã thay đổi
| Đường dẫn | Vai trò |
|---|---|
| `SportsBooking/Booking/Booking.Api/Program.cs` | `using CommonLibs.Migrations;` + gọi migration trước `app.Run()` |
| `SportsBooking/Booking/Booking.Api/Booking.Api.csproj` | Chép `Migrations\**` ra output |
| `SportsBooking/Booking/Booking.Api/Migrations/V001__init_schema.sql` | Schema Booking idempotent (6 bảng, 14 index) |
| `Base/Site/Site.Api/Program.cs` | `using` + gọi migration trước `app.Run()` |
| `Base/Site/Site.Api/Site.Api.csproj` | Chép `Migrations\**` ra output (chưa có file nào) |

Không đổi: `CommonLibs/**`, `SportsBooking/Booking/Booking.Api/SQL/BaseBooking.sql` (giữ để tham chiếu), `appsettings.json`.

## 4. Thay đổi DB
Một script mới (`V001__init_schema.sql` của Booking), **tự chạy khi service khởi động**, không cần chạy tay. `SQL/BaseBooking.sql` giữ nguyên, không còn là đường cài đặt chính. Không sửa script đã chạy. Site không thêm script.

## 5. Cách chạy và kiểm tra
- Build: `dotnet build BaseRepo.slnx` → **0 Error** (chạy 3 lần: nền, sau khi code, và tester chạy lại; số warning 958–993 là warning có sẵn, không phát sinh mới). `Booking.Api/bin/Debug/net10.0/Migrations/V001__init_schema.sql` có mặt (AC1 đạt).
- Đối chiếu V001 với `BaseBooking.sql` bằng đọc: 6 bảng, cột, DEFAULT, PK/UQ/FK/CHECK và 14 index khớp 1-1.
- **Kiểm tra thủ công cần SQL Server (chưa làm):** `dotnet run --project SportsBooking/Booking/Booking.Api`, `dotnet run --project Base/Site/Site.Api`, `dotnet run --project Base/Gateway/Gateway.Api`, rồi đối chiếu bảng `SchemaMigration` bằng SSMS/`sqlcmd`. Xem AC2–AC8 trong `02-coding-spec.md`.

## 6. Kết quả kiểm chứng
- Test: **PASS** theo yêu cầu "chỉ test bằng build" — AC1 đạt thật; AC2–AC8 **chưa verify** (cần SQL Server), không đánh PASS (xem `04-test-report.md`). Không viết unit test.
- Review: **APPROVE** vòng 1, không blocker/major, 2 minor (xem `05-review.md`).
- Code do Antigravity viết (yêu cầu `gemini-4-hydrogen-medium`; MCP có cảnh báo không tìm thấy tên model dù `antigravity_models` có liệt kê, nên chưa chắc đã dùng đúng model). 1 vòng, không phải sửa.

## 7. Rủi ro và lưu ý
- **Chưa chạy thật** AC2–AC8, nên chưa đánh ✅. Quan trọng nhất: AC4 (DB đã chạy tay `BaseBooking.sql`) và AC7 (Gateway + Site khởi động đồng thời trên `BaseRepo` trống).
- **AC4, rủi ro còn lại:** DB đã chạy tay script nhưng schema lệch bản hiện tại (bảng đã có mà khác cột) sẽ không được sửa vì V001 bỏ qua `CREATE TABLE`. Đúng ý spec (V001 là baseline). Thay đổi schema sau này phải là `V002` trở đi.
- **V001 là bất biến, kể cả comment.** Engine kiểm checksum SHA-256; sửa file đã áp dụng sẽ làm lệch checksum và chặn service khởi động. V001 còn giữ hai khối comment "LƯU Ý VẬN HÀNH" của script gốc.
- Cách `SqlBatchSplitter` tách batch với các dòng `IF ... CREATE TABLE` chỉ kiểm chứng được khi chạy thật (chưa có test đơn vị cho trường hợp này).
- Log migration chạy trước `UseDynamicLogging` (Program.cs vẫn gọi migration ngay sau `Build()`), nên phụ thuộc cấu hình logger đã đăng ký lúc build.
- Service giờ chạm DB lúc khởi động: SQL Server không kết nối được thì service không lên, thay vì lỗi ở request đầu tiên (đúng thiết kế N7-1).
- Còn 2 file `bash.exe.stackdump` chưa theo dõi bởi git (gốc repo và `.claude/docs/`): rác môi trường, **không** đưa vào commit.

## 8. Việc tồn đọng / đề xuất tiếp theo
- 🔑 Verify runtime N7-1, N7-2, N7-3 trên máy có SQL Server (AC2–AC8 của N7-3, ưu tiên AC4 và AC7).
- Sau khi verify xong cả ba: đánh ✅ N7 và thu hẹp M13/M14 thành chỉ test API (Booking vẫn cần seed `Function`/`Role_Function` cho action ghi, việc này ngoài phạm vi N7-3).
- Minor ghi chép: số Warning/kích thước V001 trong `03-implementation-log.md` (958, 15.2K) lệch `04-test-report.md` (993, 14.9K). Không ảnh hưởng code.

## 9. Liên kết
- Yêu cầu: `../N7-migration-database-tu-dong/01-requirement.md` · Spec: `02-coding-spec.md` · Log: `03-implementation-log.md` · Test: `04-test-report.md` · Review: `05-review.md`
- Phụ thuộc: `../N7-1-migration-engine-gateway/06-handover.md`
