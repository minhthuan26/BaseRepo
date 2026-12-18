# N7-1 — Cơ chế migration dùng chung (CommonLibs) + áp dụng cho Gateway · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-18 (qua lệnh `/task-run N7-1`; yêu cầu bổ sung: chỉ verify bằng build, không viết test)
- **Yêu cầu gốc:** [../N7-migration-database-tu-dong/01-requirement.md](../N7-migration-database-tu-dong/01-requirement.md) (R1–R12, mục 5–6). **Task đầu tiên của N7; N7-2 và N7-3 phụ thuộc task này.**

## 1. Phạm vi
Viết bộ chạy migration trong `CommonLibs` và gọi nó trong `Program.cs` của Gateway, trước `app.Run()`. Thứ tự bên trong: tạo DB nếu chưa có → lấy khóa → tạo bảng `SchemaMigration` → đọc `Migrations/` → chạy các file chưa áp dụng (mỗi file một transaction, tách theo `GO`) → ghi lịch sử → nhả khóa. Gateway có `V001` (schema, idempotent) và `V002` (seed admin, idempotent). Lỗi ở bất kỳ bước nào thì ném exception để service dừng (fail-fast).

**Quy ước chung cho cả N7** (N7-2, N7-3 dùng lại, không đổi):
- `Service` = `Application:ApplicationId` trong config (`Gateway`, `Site`, `AdministrativeUnit`, `Booking`). Database = `ConnectionInfo:Database`. Thư mục = `{AppContext.BaseDirectory}/Migrations` (cố định, không cấu hình thêm).
- Mỗi service chỉ cần: 1 dòng gọi trong `Program.cs`, `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />` trong `.Api.csproj`, và các file `V###__slug.sql`.

## 2. Ngoài phạm vi
- Down/rollback migration; màn hình xem lịch sử; tách bảng Site khỏi V001 của Gateway; sửa/xóa các file `SQL/Base*.sql`, `SQL/seed_*.sql` cũ (giữ nguyên).
- AdministrativeUnit, Booking, Site (N7-2, N7-3).
- Tự nâng cấp DB cũ có schema lệch (bảng có sẵn nhưng thiếu cột so với `BaseSQL.sql` hiện tại): V001 chỉ đảm bảo **bảng chưa có thì tạo**; cột thiếu xử lý bằng migration `V003+` riêng khi gặp (ghi vào handover).
- Unit test tự động (đã chốt: verify tay trên SQL Server, không chờ M1).

<!-- TOOLING:BEGIN -->
## 2b. Phân tích ảnh hưởng
Không dùng CodeGraph: gần như toàn file mới, chỉ thêm 1 lời gọi vào `Program.cs`. Đã đọc `SqlConnectionFactory.GetConnectionString()` (public, dựng chuỗi kết nối từ `ConnectionInfo`, giải mã UserName/Password) và `Gateway.Api/Program.cs` (`builder.Build()` dòng 94, `app.Run()` dòng 148).

| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `Gateway.Api/Program.cs` | Thêm bước chạm DB trước `Run()`; Gateway không lên nếu migration lỗi | Có, đúng chỗ |
| `Gateway.Api.csproj` | Thêm Content `Migrations\**` | Có |
| `CommonLibs` | Chỉ thêm thư mục mới, không sửa file cũ | Không |
<!-- TOOLING:END -->

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung thay đổi |
|---|---|---|
| `CommonLibs/Migrations/MigrationScript.cs` | Tạo | Record: `Version`, `Name`, `FileName`, `Content`, `Checksum` |
| `CommonLibs/Migrations/MigrationScriptLoader.cs` | Tạo | Đọc `*.sql` trong thư mục, kiểm tên theo R10, kiểm trùng số, tính checksum, sắp theo `Version` |
| `CommonLibs/Migrations/SqlBatchSplitter.cs` | Tạo | Tách script theo dòng chỉ có `GO` |
| `CommonLibs/Migrations/DatabaseMigrationRunner.cs` | Tạo | Tạo DB, khóa, bảng lịch sử, so checksum, chạy từng file trong transaction, log |
| `CommonLibs/Migrations/MigrationExtensions.cs` | Tạo | `RunDatabaseMigrationsAsync(this IHost host)` — lấy `IConfiguration`/`ILogger` từ `host.Services`, gọi runner |
| `Base/Gateway/Gateway.Api/Program.cs` | Sửa | Thêm `await app.RunDatabaseMigrationsAsync();` ngay sau `var app = builder.Build();` |
| `Base/Gateway/Gateway.Api/Gateway.Api.csproj` | Sửa | Thêm `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />` cạnh dòng `SQL\**` |
| `Base/Gateway/Gateway.Api/Migrations/V001__init_schema.sql` | Tạo | Nội dung tương đương `SQL/BaseSQL.sql`, bỏ `USE`, mỗi `CREATE TABLE`/index/constraint bọc idempotent |
| `Base/Gateway/Gateway.Api/Migrations/V002__seed_admin_account.sql` | Tạo | Nội dung tương đương `SQL/seed_admin_account.sql`, idempotent |
| `.claude/rules/convention-sql.md` | Sửa | Thêm mục "Migration tự động": tên file `V###__slug.sql`, thư mục `Migrations/`, ngoại lệ không `USE`, không sửa file đã áp dụng (checksum chặn) |

> Coder không được sửa file ngoài danh sách này nếu chưa báo lại. **Không** đọc/sửa `appsettings.json`.

## 4. Thay đổi cơ sở dữ liệu
Bảng lịch sử do runner tự tạo (`dbo.SchemaMigration`), không viết thành file migration:

```sql
IF OBJECT_ID(N'dbo.SchemaMigration', N'U') IS NULL
CREATE TABLE dbo.SchemaMigration (
    [Service]     NVARCHAR(100)  NOT NULL,
    [Version]     INT            NOT NULL,
    [Name]        NVARCHAR(200)  NOT NULL,
    [Checksum]    CHAR(64)       NOT NULL,   -- SHA-256 hex
    [AppliedDate] DATETIME2(3)   NOT NULL CONSTRAINT DF_SchemaMigration_AppliedDate DEFAULT SYSDATETIME(),
    [ExecutionMs] INT            NOT NULL,
    CONSTRAINT PK_SchemaMigration PRIMARY KEY CLUSTERED ([Service], [Version])
);
```
(Bảng hạ tầng, không có `AutoId`/cột audit — đã chốt ở câu 2 của yêu cầu.)

**Yêu cầu kỹ thuật cho runner** (coder không tự đổi hướng):
1. **Tạo DB:** nối tới `master` bằng cùng chuỗi kết nối (đổi `InitialCatalog`); `IF DB_ID(@name) IS NULL` thì chạy `CREATE DATABASE` với tên đã `QUOTENAME` (tham số hóa qua `sp_executesql`, không nối chuỗi). Gặp lỗi 1801 (DB đã tồn tại do service khác vừa tạo) thì bỏ qua. Lỗi thiếu quyền (262/229/…) → ném lỗi nêu rõ thiếu quyền `CREATE DATABASE`.
2. **Khóa:** trên **một connection dùng suốt lượt chạy** tới DB đích, gọi `sp_getapplock @Resource = N'SchemaMigration', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 60000`; trả về < 0 thì ném lỗi "không lấy được khóa". Nhả bằng `sp_releaseapplock` trong `finally`. Khóa theo DB (không theo service) để Gateway và Site cùng `BaseRepo` không đua nhau tạo bảng lịch sử.
3. **Checksum:** SHA-256 của nội dung UTF-8 **đã bỏ BOM và đổi CRLF → LF** (để git `autocrlf` không làm checksum lệch giữa các máy). Với mỗi file đã có trong lịch sử của `Service` này: checksum khác → ném lỗi, dừng, không chạy gì tiếp.
4. **Kiểm thứ tự:** file chưa áp dụng có `Version` nhỏ hơn `Version` lớn nhất đã áp dụng → ném lỗi (không chạy ngược). Trùng số hoặc tên không khớp regex `^V(\d{3})__([a-z0-9_]+)\.sql$` → ném lỗi nêu tên file. Có file đã áp dụng nhưng không còn trong thư mục → chỉ ghi cảnh báo, không dừng.
5. **Chạy một file:** `BeginTransaction` → chạy từng batch (đã tách `GO`) với `CommandTimeout = 300s` → `INSERT` dòng `SchemaMigration` (tham số hóa) → `Commit`. Lỗi → `Rollback`, ném exception kèm `FileName`, số batch, `SqlException.Number`, message (không kèm nội dung script).
6. **Tách `GO`:** dòng mà sau `Trim()` đúng bằng `GO` (không phân biệt hoa thường); bỏ batch rỗng. Ghi rõ trong comment: không xử lý `GO` nằm trong chuỗi/block comment nhiều dòng (script migration không được viết như vậy).
7. **Log (`ILogger`):** mỗi file: `Migration {Service} V{Version} {FileName} applied in {Ms}ms`; tổng kết `N applied, M skipped`. Không log nội dung script, mật khẩu, chuỗi kết nối.
8. **Lỗi:** dùng `AppException` hiện có, mã `[Migration_Runner_{Method}-NN]` (coder xác nhận chữ ký constructor, báo lại nếu cần `HttpStatusCode`). Không nuốt exception.
9. Thư mục `Migrations/` không tồn tại hoặc rỗng → vẫn tạo DB + bảng lịch sử, log "no migrations", thoát bình thường.

**V001 / V002 Gateway:**
- V001: lấy `SQL/BaseSQL.sql` làm nguồn. Bỏ `USE`. Bọc mỗi `CREATE TABLE` bằng `IF OBJECT_ID(N'dbo.tbl_X', N'U') IS NULL`, mỗi index/constraint rời bằng kiểm tra `sys.indexes`/`sys.objects`. Giữ nguyên tên bảng/cột/kiểu. Nếu file có nội dung không bọc idempotent được (SP, view…) thì dùng `CREATE OR ALTER`.
- V002 (**sửa vòng 1, 2026-12-18**): lấy `SQL/seed_admin_account.sql` làm nguồn logic, nhưng phải **tự chứa** để chạy được trên DB trống. Giữ nguyên phần Site `MAIN`, Role `ADMIN`, danh sách 39 `FunctionId`, gán `tbl_Role_Function`, gán `tbl_User_Role` (chỉ khi user `admin` đã có). **Thêm trước phần gán quyền:** seed catalog `tbl_Modules` → `tbl_Screens` → `tbl_Functions` (insert-only, `IF NOT EXISTS` theo khóa nghiệp vụ) cho đủ 39 FunctionId, để FK `FK_tbl_Role_Function_Function` không bị vi phạm. Nhóm Function theo controller/service (đọc `[RequireFunction("...")]` trong code để biết action thuộc controller nào; đặt Module/Screen theo tên service/controller tương ứng), tôn trọng FK Module→Site, Screen→Module, Function→Screen và độ dài cột (`FunctionId` VARCHAR(20)). Hàng đã có (kể cả bị sửa tay) giữ nguyên, không ghi đè. **Vòng sửa 2:** `AssignRolePermissions` (21 ký tự) vượt `FunctionId VARCHAR(20)` của schema gốc nên gây lỗi cắt chuỗi 8152 → **loại khỏi seed**, còn **38** FunctionId; để lại comment giải thích trong V002; mở rộng cột là việc riêng (ngoài N7-1). **Không tạo `tbl_Users`** (SQL không mã hóa được mật khẩu; user `admin` tạo tay như hiện nay), **không đổi** giá trị seed khác, **không log**. Thứ tự V001 → V002.
- Cả hai file không chứa `CREATE DATABASE`/`USE`.

## 5. API / giao diện
Không có API/UI mới. Thay đổi hành vi khởi động: Gateway chạy migration trước khi nhận request; lỗi migration → process thoát, log nêu file + lỗi.

## 6. Tên theo convention
- Namespace `CommonLibs.Migrations`; class `MigrationScript`, `MigrationScriptLoader`, `SqlBatchSplitter`, `DatabaseMigrationRunner`, static `MigrationExtensions` (PascalCase, một class một file; method `RunDatabaseMigrationsAsync` là extension nên giữ hậu tố `Async` như extension method của framework — repository mới là nơi quy ước bỏ `Async`).
- Field private `_camelCase`; `CancellationToken` truyền xuyên suốt.
- Bảng `SchemaMigration` PascalCase, số ít, không tiền tố (đúng mục "service mới" trong `convention-sql.md`); PK `PK_SchemaMigration`, default `DF_SchemaMigration_AppliedDate`.
- File migration `V###__slug_snake.sql` (R10).

## 7. Luồng xử lý dự kiến
`Program.cs` → `app.RunDatabaseMigrationsAsync()` → đọc `Application:ApplicationId` + `ConnectionInfo` → `SqlConnectionFactory.GetConnectionString()` → (master) tạo DB nếu thiếu → mở connection DB đích → `sp_getapplock` → tạo `SchemaMigration` nếu thiếu → `MigrationScriptLoader` đọc `Migrations/` → đối chiếu lịch sử (checksum, thứ tự) → với mỗi file chưa áp dụng: transaction → batch → ghi lịch sử → commit → nhả khóa → `app.Run()`.

## 8. Tiêu chí nghiệm thu
Verify chạy thật cần SQL Server 🔑 (máy dev hiện chưa có); chạy trên máy có SQL Server rồi ghi kết quả vào `05-test-report.md`.

| # | Tiêu chí (kiểm tra được) | Loại test |
|---|---|---|
| AC1 | `dotnet build BaseRepo.slnx` 0 Error; `bin/.../Migrations/` của Gateway.Api chứa V001, V002 | Build |
| AC2 | DB `BaseRepo` chưa tồn tại → chạy Gateway: DB được tạo, `SchemaMigration` có 2 dòng (Service=`Gateway`, Version 1 và 2), `tbl_Site` có `MAIN`, `tbl_Roles` có `ADMIN`, `tbl_Functions` có đủ 38 FunctionId và `tbl_Role_Function` gán đủ 38 cho `ADMIN` (không gồm `AssignRolePermissions`, xem mục 4), Gateway lên bình thường (không vi phạm FK). `tbl_Users` **không** có admin cho tới khi tạo tay | Thủ công 🔑 |
| AC3 | Khởi động Gateway lần 2 → log "0 applied, 2 skipped", `SchemaMigration` vẫn 2 dòng, số dòng các bảng không đổi | Thủ công 🔑 |
| AC4 | DB `BaseRepo` đã có bảng do chạy tay `BaseSQL.sql` + `seed_admin_account.sql`, chưa có `SchemaMigration` → chạy Gateway: không lỗi, dữ liệu cũ không đổi, không nhân đôi admin, `SchemaMigration` có V001, V002 | Thủ công 🔑 |
| AC5 | Thêm file `V003__test.sql` cố ý lỗi cú pháp → Gateway dừng, log nêu `V003__test.sql` + số lỗi SQL, **không** có dòng V003 trong `SchemaMigration`, các thay đổi của V003 bị rollback | Thủ công 🔑 |
| AC6 | Sửa một ký tự trong `V001__init_schema.sql` sau khi đã áp dụng → Gateway dừng với lỗi checksum nêu rõ V001 | Thủ công 🔑 |
| AC7 | Hai file cùng `V003__` hoặc tên `v3_abc.sql` → Gateway dừng, log nêu file sai | Thủ công 🔑 |
| AC8 | Chạy 2 process Gateway cùng lúc trên DB trống → không script nào chạy 2 lần (`SchemaMigration` vẫn 2 dòng), cả hai lên được hoặc bên sau chờ rồi bỏ qua | Thủ công 🔑 |
| AC9 | Tài khoản SQL không có quyền `CREATE DATABASE`, DB chưa tồn tại → Gateway dừng, log nêu thiếu quyền tạo DB | Thủ công 🔑 |
| AC10 | Log migration không chứa nội dung script, mật khẩu admin, chuỗi kết nối | Soát log |
| AC11 | Checksum không đổi khi cùng file lưu CRLF hoặc LF | Thủ công |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` (AC1). Chạy thật: `dotnet run --project Base/Gateway/Gateway.Api` trên máy có SQL Server.
- Bước verify AC2–AC9 theo từng ca ở mục 8; dùng SSMS/`sqlcmd` đối chiếu `SchemaMigration` và số dòng bảng.
