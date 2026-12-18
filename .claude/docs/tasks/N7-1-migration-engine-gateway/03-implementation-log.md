# N7-1 — Cơ chế migration dùng chung (CommonLibs) + áp dụng cho Gateway · Implementation Log

- **Người thực hiện:** Antigravity (model `gemini-4-hydrogen-medium`, qua MCP `use_antigravity`), Claude kiểm tra diff + build · **Ngày:** 2026-12-18 · **Vòng:** 1
- **Commit gốc:** `aca70bf00617ea0e928e632af1f00f6d03bb3e83` (cây làm việc chỉ có các file runtime `CommonLibs/BaseRabbitMQ/db/**` thay đổi sẵn, không liên quan)

## 1. File đã tạo/sửa
| Đường dẫn | Tạo/Sửa | Tóm tắt |
|---|---|---|
| `CommonLibs/Migrations/MigrationScript.cs` | Tạo | Record `MigrationScript` |
| `CommonLibs/Migrations/MigrationScriptLoader.cs` | Tạo | Đọc `*.sql`, kiểm tên theo regex R10, chặn trùng số, checksum SHA-256 (bỏ BOM, CRLF→LF) |
| `CommonLibs/Migrations/SqlBatchSplitter.cs` | Tạo | Tách batch theo dòng `GO` |
| `CommonLibs/Migrations/DatabaseMigrationRunner.cs` | Tạo | Tạo DB qua `master`, `sp_getapplock`, bảng `SchemaMigration`, kiểm checksum/thứ tự, chạy từng file trong transaction, `AppException` |
| `CommonLibs/Migrations/MigrationExtensions.cs` | Tạo | `RunDatabaseMigrationsAsync(this IHost host, CancellationToken)` |
| `Base/Gateway/Gateway.Api/Program.cs` | Sửa | `using CommonLibs.Migrations;` + `await app.RunDatabaseMigrationsAsync();` sau `Build()` |
| `Base/Gateway/Gateway.Api/Gateway.Api.csproj` | Sửa | Content `Migrations\**` |
| `Base/Gateway/Gateway.Api/Migrations/V001__init_schema.sql` | Tạo | Từ `BaseSQL.sql`, bỏ `USE`, idempotent |
| `Base/Gateway/Gateway.Api/Migrations/V002__seed_admin_account.sql` | Tạo | Từ `seed_admin_account.sql`, bỏ `USE` |
| `.claude/rules/convention-sql.md` | Sửa | Thêm mục "Migration tự động" |
| `.gitignore` | Sửa (**ngoài danh sách spec**) | `CommonLibs/BaseRabbitMQ/db/` + `/log/` → `CommonLibs/BaseRabbitMQ/*`. Không có trong spec, không có trong `git status` đầu phiên; chưa rõ do Antigravity hay do người dùng sửa giữa chừng |

## 2. Quyết định kỹ thuật
- Runner nhận `serviceName`, `connectionString`, thư mục; `MigrationExtensions` lấy chuỗi kết nối từ `SqlConnectionFactory.GetConnectionString()`.
- Lỗi dùng `AppException(message, HttpStatusCode.InternalServerError)`, mã `[Migration_Runner_{Method}-NN]`.
- Tạo DB bỏ qua lỗi 1801; lỗi quyền (262/229/230/297/916/15247) báo riêng.
- Thư mục `Migrations/` rỗng/không có: log "no migrations", thoát sớm (khóa vẫn được nhả trong `finally`).

## 3. Điểm lệch so với spec
- **`.gitignore` bị sửa ngoài phạm vi** (xem mục 1): cần người dùng quyết định hoàn tác hay giữ.
- **Spec sai về seed admin (lỗi của spec, không phải của coder):** AC2 viết "`tbl_Users` có tài khoản `admin`", nhưng `seed_admin_account.sql` gốc **cố ý không tạo `tbl_Users`** (không mã hóa password được bằng SQL, xem comment đầu file) và chỉ gán quyền cho admin đã có. Hệ quả: trên DB trống V002 không thể tạo user admin.
- **Lỗi thực tế trên DB trống (V002):** V001 tạo FK `FK_tbl_Role_Function_Function` → `tbl_Functions(FunctionId)`, còn V002 chèn 39 `FunctionId` vào `tbl_Role_Function` mà không seed `tbl_Modules`/`tbl_Screens`/`tbl_Functions` → vi phạm FK, V002 rollback, **Gateway không khởi động được trên DB trống** (fail-fast). Script gốc chỉ chạy được khi catalog Function đã được tạo qua API. Chưa xác minh bằng chạy thật (không có SQL Server), kết luận từ đọc V001/V002.

## 3b. Vòng sửa (đã dùng 2/2)
- **Vòng 1 (2026-12-18):** người dùng chọn "seed catalog đầy đủ" (Site MAIN → `tbl_Modules` → `tbl_Site_Module` → `tbl_Screens` → `tbl_Functions`, insert-only) và **không tạo `tbl_Users`**. Spec mục 4 và AC2 đã sửa theo. Antigravity chỉ sửa V002. Module seed: `GATEWAY`, `SITE`, `ADMINISTRATIVE_UNIT`; Screen theo controller (`USER`, `SITE`, `SITE_MODULE`, `MODULE`, `SCREEN`, `FUNCTION`, `ROLE`, `ROLE_FUNCTION`, `USER_ROLE`, `PROVINCE`, `WARD`).
- **Vòng 2 (2026-12-18):** phát hiện `AssignRolePermissions` (21 ký tự) vượt `FunctionId VARCHAR(20)` ở cả `BaseSQL.sql` gốc lẫn V001 → `INSERT` vào table variable `VARCHAR(20)` lỗi 8152, V002 sẽ fail trên mọi DB. Loại hàm này (và screen `PERMISSION`) khỏi seed, còn **38** FunctionId; có comment trong V002. Spec mục 4 và AC2 đã sửa (38).
- **`.gitignore`:** người dùng chọn **giữ nguyên** thay đổi (chấp nhận ngoại lệ ngoài danh sách spec).
- **Còn tồn đọng:** cột `FunctionId` cần mở rộng (ví dụ `VARCHAR(50)`) bằng migration riêng; sau đó seed thêm `AssignRolePermissions`. Hiện non-admin Role được gán `AssignRolePermissions` không thể lưu vào `tbl_Functions` (lỗi có từ trước N7). Nên thêm mã `N` riêng.

## 4. Kết quả build
- `dotnet build BaseRepo.slnx`: ✅ 0 Error sau mỗi vòng (Claude chạy lại độc lập). `bin/Debug/net10.0/Migrations/` của Gateway.Api có V001, V002 (AC1 đạt).

## 5. Việc cần chú ý cho Tester / Reviewer
- Người dùng yêu cầu **chỉ kiểm tra bằng build, không viết test**: Tester không viết unit test; chạy build và đối chiếu AC bằng đọc code.
- Reviewer: soát kỹ `DatabaseMigrationRunner` (khóa, rollback, checksum, thứ tự), `SqlBatchSplitter`, và vấn đề V002 ở mục 3.
- Cảnh báo từ MCP: "Model 'gemini-4-hydrogen-medium' was not found in `agy models` output", dù `antigravity_models` có liệt kê id này; chưa chắc agy đã dùng đúng model.
- AC2–AC9 vẫn cần SQL Server 🔑, không verify được trên máy hiện tại.
