# N7-1 — Cơ chế migration dùng chung (CommonLibs) + áp dụng cho Gateway · Bàn giao

- **Ngày:** 2026-12-18 · **Trạng thái:** 🟡 một phần (code + build + review xong; **chưa chạy thật trên SQL Server**) · **Sprint:** —

## 1. Tóm tắt
Khi Gateway khởi động, các script SQL trong `Migrations/` chưa từng áp dụng trên DB `BaseRepo` được tự chạy theo thứ tự phiên bản, mỗi script đúng một lần, ghi lịch sử vào bảng `SchemaMigration`. Cơ chế nằm trong `CommonLibs/Migrations/` nên N7-2 (AdministrativeUnit) và N7-3 (Booking, Site) chỉ cần thêm 1 dòng gọi + file `V###__*.sql`. Gateway có sẵn `V001` (schema) và `V002` (seed Site `MAIN`, Role `ADMIN`, catalog Module/Screen/Function, gán quyền). Lỗi bất kỳ ở bước nào → exception → Gateway không lên (fail-fast).

Thuật ngữ: **migration** = một file `V###__slug.sql` chạy một lần; **idempotent** = chạy lại không lỗi, không nhân đôi dữ liệu; **checksum** = SHA-256 của nội dung file, lưu khi áp dụng để phát hiện file bị sửa sau đó.

## 2. Giải thích luồng xử lý
Điểm vào: `Base/Gateway/Gateway.Api/Program.cs:96-97` gọi `await app.RunDatabaseMigrationsAsync();` ngay sau `builder.Build()`, trước pipeline và `app.Run()`.

```
Program.cs → MigrationExtensions.RunDatabaseMigrationsAsync (IHost)
   │  đọc Application:ApplicationId (= Service) + SqlConnectionFactory.GetConnectionString()
   │  thư mục = {AppContext.BaseDirectory}/Migrations
   ▼
DatabaseMigrationRunner.RunAsync(service, connStr, dir)
   1. EnsureDatabaseExistsAsync     → kết nối master, CREATE DATABASE nếu DB_ID IS NULL (tên qua QUOTENAME)
   2. mở connection tới DB đích, AcquireAppLockAsync  → sp_getapplock 'SchemaMigration', Exclusive, Session, 60s
   3. EnsureSchemaMigrationTableAsync → tạo dbo.SchemaMigration nếu chưa có
   4. MigrationScriptLoader.Load    → đọc *.sql, kiểm tên ^V(\d{3})__([a-z0-9_]+)\.sql$, trùng số, tính checksum
   5. GetAppliedMigrationsAsync     → lịch sử của Service này
   6. ValidateAndSelectPendingScripts → checksum khác = lỗi; số nhỏ hơn số lớn nhất đã áp dụng = lỗi; còn lại là "pending"
   7. ExecuteMigrationScriptAsync   → mỗi file: BeginTransaction → SqlBatchSplitter.Split (theo dòng GO) → chạy từng batch
                                       (timeout 300s) → INSERT SchemaMigration → Commit; lỗi → Rollback + AppException
   8. finally: ReleaseAppLockAsync  → sp_releaseapplock
```

- Chỗ validate: `DatabaseMigrationRunner.cs` (`ValidateAndSelectPendingScripts`, ~dòng 264) và `MigrationScriptLoader` (tên/trùng số).
- Chỗ xử lý lỗi: mã `[Migration_Runner_{Method}-NN]` bằng `AppException` (HttpStatusCode.InternalServerError); lỗi thiếu quyền tạo DB có thông báo riêng; lỗi 1801 (DB vừa được service khác tạo) bị bỏ qua.
- Chỗ chạm DB: master (tạo DB), `dbo.SchemaMigration` (đọc/ghi lịch sử), và mọi thứ trong V001/V002.
- Không có kiểm tra quyền người dùng: đây là bước khởi động, không phải API.

## 3. File đã thay đổi
| Đường dẫn | Vai trò |
|---|---|
| `CommonLibs/Migrations/MigrationScript.cs` | Record dữ liệu một script |
| `CommonLibs/Migrations/MigrationScriptLoader.cs` | Đọc thư mục, kiểm tên, checksum (bỏ BOM, CRLF→LF) |
| `CommonLibs/Migrations/SqlBatchSplitter.cs` | Tách script theo dòng `GO` |
| `CommonLibs/Migrations/DatabaseMigrationRunner.cs` | Trình chạy chính (tạo DB, khóa, lịch sử, transaction) |
| `CommonLibs/Migrations/MigrationExtensions.cs` | `RunDatabaseMigrationsAsync(this IHost)` — điểm gọi cho mọi service |
| `Base/Gateway/Gateway.Api/Program.cs` | Gọi migration trước khi chạy pipeline |
| `Base/Gateway/Gateway.Api/Gateway.Api.csproj` | Copy `Migrations\**` ra output |
| `Base/Gateway/Gateway.Api/Migrations/V001__init_schema.sql` | Schema Gateway/Site (từ `BaseSQL.sql`, idempotent, bỏ `USE`) |
| `Base/Gateway/Gateway.Api/Migrations/V002__seed_admin_account.sql` | Seed Site `MAIN`, Role `ADMIN`, catalog 38 Function, gán quyền (idempotent, insert-only) |
| `.claude/rules/convention-sql.md` | Thêm mục "Migration tự động" |
| `.gitignore` | **Ngoài spec**, người dùng chọn giữ: `CommonLibs/BaseRabbitMQ/*` |

## 4. Thay đổi DB
- Bảng hạ tầng `dbo.SchemaMigration` (`Service`, `Version`, `Name`, `Checksum`, `AppliedDate`, `ExecutionMs`; PK `(Service, Version)`), do runner tự tạo.
- V001, V002 áp dụng tự động khi Gateway khởi động. Các file cũ `Gateway.Api/SQL/BaseSQL.sql`, `seed_admin_account.sql` giữ nguyên, không bị sửa.
- Cách thêm migration mới: thêm `V003__ten_ngan.sql` vào `Gateway.Api/Migrations/` (script chạy lại được, không `USE`, không `CREATE DATABASE`), build, khởi động lại.

## 5. Cách chạy và kiểm tra
- Đã chạy: `dotnet build BaseRepo.slnx` → **0 Error** (Claude chạy lại độc lập sau mỗi vòng); `Gateway.Api/bin/Debug/net10.0/Migrations/` có V001, V002.
- Theo yêu cầu người dùng: **không viết test tự động**; Tester chỉ build và đối chiếu AC bằng đọc code.
- **Chưa kiểm chứng (cần SQL Server 🔑):** AC2–AC9 trong `02-coding-spec.md` mục 8 (DB trống, chạy lại, DB đã chạy tay, script lỗi → rollback, checksum bị sửa, tên sai/trùng số, 2 process cùng lúc, thiếu quyền `CREATE DATABASE`). Lệnh: `dotnet run --project Base/Gateway/Gateway.Api`, đối chiếu `SELECT * FROM dbo.SchemaMigration` bằng SSMS/`sqlcmd`.

## 6. Kết quả kiểm chứng
- Test: PASS theo build + đọc code, không có AC "Không đạt" (xem `04-test-report.md`).
- Review: APPROVE, không blocker/major (xem `05-review.md`).
- Vòng sửa dùng 2/2 (xem `03-implementation-log.md` mục 3b).

## 7. Rủi ro và lưu ý
- **Chưa chạy thật lần nào.** Kết luận đạt là từ build + đọc code; V001/V002 và `sp_getapplock` cần thử trên SQL Server trước khi coi là xong.
- **Spec đã sai 2 chỗ, phát hiện khi review:** (1) seed gốc cố ý không tạo `tbl_Users`, nên V002 **không tạo user `admin`**; user này vẫn phải tạo tay, rồi gán `tbl_User_Role` bằng cách chạy tay `SQL/seed_admin_account.sql` hoặc qua API (V002 chỉ gán nếu user đã có lúc chạy); (2) `AssignRolePermissions` (21 ký tự) vượt cột `FunctionId VARCHAR(20)`, bị loại khỏi seed → còn 38 FunctionId.
- Hai process cùng `CREATE DATABASE` có thể gặp lỗi 1807/4060/911/945 (chỉ bỏ qua 1801); hiếm, process sau dừng (fail-fast), cần thử ở N7-3 AC7/AC8.
- DB cũ có bảng nhưng thiếu cột so với `BaseSQL.sql` hiện tại **không** được tự nâng cấp (V001 chỉ tạo bảng chưa có).
- Tài khoản SQL của service cần quyền DDL (và `CREATE DATABASE` nếu DB chưa có); cấp quyền là việc hạ tầng.
- Khi migration lỗi thì Gateway không khởi động — đúng thiết kế, nhưng deploy phải theo dõi log lúc lên.
- Cảnh báo MCP về model: "Model 'gemini-4-hydrogen-medium' was not found in `agy models` output" dù id có trong danh sách; chưa chắc `agy` dùng đúng model.

## 8. Việc tồn đọng / đề xuất tiếp theo
- **N7-2, N7-3** (đã có spec, chờ duyệt) — cần N7-1 xong.
- **N10 (đã có trong roadmap):** mở rộng cột `FunctionId` (VD `VARCHAR(50)`) cho `tbl_Functions`/`tbl_Role_Function` bằng migration `V003`, rồi seed `AssignRolePermissions`. Lưu ý: N10 khi làm phải dùng cơ chế migration của N7-1 (file `V003` mới, không sửa V001).
- Minor từ review, nên dọn ở N7-2: bỏ `GetService<SqlConnectionFactory>()` thừa trong `MigrationExtensions.cs:30` (DI chỉ đăng ký `ISqlConnectionFactory`, nhánh `new` mới là đường chạy thật); bắt riêng `OperationCanceledException` thay vì bọc thành `AppException` (`DatabaseMigrationRunner.cs:358`); cân nhắc retry khi tạo DB đồng thời.
- Verify runtime N7-1 trên máy có SQL Server (🔑) rồi mới đánh ✅.

## 9. Liên kết
- Yêu cầu: `../N7-migration-database-tu-dong/01-requirement.md` · Spec: `02-coding-spec.md` · Log: `03-implementation-log.md` · Test: `04-test-report.md` · Review: `05-review.md`
