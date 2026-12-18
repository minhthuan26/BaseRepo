# N7-1 — Cơ chế migration dùng chung (CommonLibs) + áp dụng cho Gateway · Code Review

- **Reviewer:** Claude (tự review, chế độ B) · **Ngày:** 2026-12-18 · **Vòng:** 1
- Phương pháp: đọc toàn bộ file mới trong `CommonLibs/Migrations/`, diff `Program.cs`/`.csproj`/`.gitignore`/`convention-sql.md`, đối chiếu V001 với `SQL/BaseSQL.sql` và V002 với spec mục 4. Không chạy được SQL Server nên các rủi ro runtime chỉ là nhận định từ code.

## 1. Phát hiện
| Mức độ | File:dòng | Vấn đề | Gợi ý sửa |
|---|---|---|---|
| minor | `CommonLibs/Migrations/DatabaseMigrationRunner.cs:131-142` | Đua `CREATE DATABASE` giữa 2 process: chỉ bỏ qua lỗi 1801. Lỗi 1807 (không lấy được exclusive lock trên `model`) và trường hợp process B thấy `DB_ID` khác NULL khi A chưa tạo xong (B mở kết nối DB đích lỗi 4060/911/945 ở dòng 59) vẫn làm process sau dừng. Mức độ: hiếm (cả 2 service phải khởi động đúng cùng lúc trên SQL Server trống). Hậu quả là fail-fast, lần khởi động lại sau sẽ qua, không hỏng dữ liệu. Chưa cần xử lý trong N7-1. | Ghi vào handover. Nếu thực tế gặp: bọc `EnsureDatabaseExistsAsync` + `OpenAsync` bằng retry 3 lần, cách 2s, bắt 1807/4060/911/945. Nên gắn vào N7-2 (khi có nhiều service dùng chung `BaseRepo`) thay vì làm ở đây. |
| minor | `CommonLibs/Migrations/MigrationExtensions.cs:30-31` | `GetService<SqlConnectionFactory>()` luôn trả null vì DI chỉ đăng ký `ISqlConnectionFactory` (`ServiceCollectionExtensions.cs:134`). Nhánh fallback `new SqlConnectionFactory(...)` mới là đường chạy thật. Hoạt động đúng nhưng gây hiểu lầm. | Dùng `new SqlConnectionFactory(...)` thẳng, bỏ `GetService`. Lưu ý `GetConnectionString()` có sẵn dòng log dựng chuỗi kết nối (code cũ, ngoài phạm vi), thêm 1 lần gọi thì thêm 1 dòng log đó. |
| minor | `DatabaseMigrationRunner.cs:358-365` | `catch (Exception ex) when (ex is not AppException)` cũng bọc `OperationCanceledException` thành `AppException` mã `-02`, nên khi host dừng giữa lúc migrate thì báo như lỗi migration. Rollback vẫn đúng. | Thêm `catch (OperationCanceledException) { rollback; throw; }` trước nhánh trên. |
| minor | `DatabaseMigrationRunner.cs:354,362` | Thông điệp lỗi chèn `SqlException.Message`. Message SQL có thể kèm giá trị dữ liệu (ví dụ "duplicate key value is (...)"). Không lộ nội dung script, mật khẩu hay chuỗi kết nối, nên không vi phạm AC10, chỉ ghi nhận. | Không cần sửa. Với seed có dữ liệu nhạy cảm thì lưu ý khi viết script sau này. |
| minor | `Migrations/V002__seed_admin_account.sql:186-198` | V002 chỉ gán `tbl_User_Role` nếu user `admin` đã tồn tại tại thời điểm chạy. Trên DB trống, sau khi người dùng tạo tay `admin`, V002 đã được ghi lịch sử nên sẽ không tự gán Role. Phải chạy tay `SQL/seed_admin_account.sql` hoặc gán qua API. Đây đúng như spec/AC2 đã chốt ("tạo tay"), nhưng chưa thấy ghi vào hướng dẫn vận hành. | Ghi rõ vào `06-handover.md`; cân nhắc migration `V003` riêng (idempotent) nếu muốn tự gán khi admin xuất hiện. |
| minor | `V002__seed_admin_account.sql:170-181` | `UPDATE`/`INSERT` `tbl_Role_Function` lọc theo `RoleId` mà không lọc `SiteId`. Giống nguyên bản `seed_admin_account.sql`, không phải hồi quy; nếu DB có Role `ADMIN` ở Site khác thì `UPDATE` chạm cả dòng Site đó. | Giữ nguyên (đúng phạm vi "tương đương bản gốc"); cân nhắc thêm `AND rf.SiteId = @SiteId` ở migration sau. |
| minor | `.gitignore:169` | Ngoài danh sách spec mục 3. Người dùng đã chấp nhận ngoại lệ nên không tính lỗi. Ghi nhận để handover nhắc đúng nguồn gốc. | Không cần sửa. |

Không có `blocker` hay `major`.

## 2. Đánh giá theo tiêu chí
- **Đúng spec:** Đủ 9 file trong mục 3, không thấy file thừa (trừ `.gitignore` đã được chấp nhận). 9 yêu cầu kỹ thuật mục 4:
  1. Tạo DB: kết nối `master`, `DB_ID(@dbName)`, `QUOTENAME` + `sp_executesql`, tham số hóa; 1801 bỏ qua; 262/229/230/297/916/15247 báo thiếu quyền. Đạt.
  2. Khóa: `sp_getapplock` Exclusive, `@LockOwner='Session'`, timeout 60000, trả về < 0 thì ném lỗi; một `SqlConnection` dùng suốt (dòng 58-101); `sp_releaseapplock` trong `finally`, chỉ khi đã lấy được khóa. `BeginTransaction` trên cùng connection không ảnh hưởng khóa vì owner là Session (đúng, owner=Transaction mới gây vấn đề). Đạt.
  3. Checksum: SHA-256 trên nội dung bỏ BOM + CRLF→LF; so sánh với lịch sử trước khi chạy bất kỳ file nào (`ValidateAndSelectPendingScripts` chạy hết, rồi mới thực thi). Đạt.
  4. Thứ tự/tên/trùng số: regex đúng spec, `Load-02` cho trùng số, `Validate-02` cho thứ tự ngược; file đã áp dụng mà thiếu thì chỉ cảnh báo. Đạt.
  5. Một file một transaction, `CommandTimeout=300`, `INSERT SchemaMigration` tham số hóa nằm trong cùng transaction rồi commit, lỗi rollback kèm `FileName`/batch/`Number`, không kèm nội dung script. Đạt.
  6. Tách `GO` đúng spec, có comment giới hạn. Đạt. `AppendLine` dùng newline hệ điều hành nhưng không ảnh hưởng checksum (tính trước khi tách).
  7. Log: đúng mẫu spec, không log `Content`/chuỗi kết nối. Đạt.
  8. `AppException`, mã `[Migration_Runner_*]`, không nuốt lỗi. Đạt.
  9. Thư mục thiếu/rỗng: vẫn tạo DB + bảng lịch sử rồi thoát; `return` trong `try` vẫn nhả khóa nhờ `finally`. Đạt.
- **V001 so với `BaseSQL.sql`:** đối chiếu cả 9 bảng, tên bảng/cột/kiểu/NULL/default/PK/UQ/FK/index khớp từng dòng (kể cả các chỗ lệch kiểu có sẵn như `Roles.SiteId VARCHAR(50)`, `Functions.ScreenId VARCHAR(50)`). Thứ tự FK đúng (Site, Users, Modules, Site_Module, Screens, Functions, Roles, User_Role, Role_Function). Khác biệt duy nhất: bỏ `USE`, bọc `IF OBJECT_ID ... IS NULL` / `IF NOT EXISTS sys.indexes`, bỏ các comment giải thích. Không có sai khác về schema.
- **V002:** tự chứa, thứ tự Site → Role → Module → Site_Module → Screen → Function → Role_Function → User_Role; insert-only qua `NOT EXISTS`; đếm được 38 FunctionId ở cả `@SeedFunctions` và `@Functions`, dài nhất 19 ký tự (≤ 20); `AssignRolePermissions` đã loại và có comment; Screen/Module ID trong giới hạn cột. Không tạo `tbl_Users`, không `USE`/`CREATE DATABASE`, không chứa secret.
- **Đúng convention:** Namespace `CommonLibs.Migrations`, một class một file, field `_camelCase`, mã lỗi đúng khuôn, tên file migration theo R10, `CancellationToken` được truyền xuống mọi lệnh I/O (riêng release lock/rollback cố ý dùng `CancellationToken.None`, hợp lý).
- **Hiệu quả:** chạy một lần lúc khởi động, một connection, không có N+1. `ReadAllText` đọc cả file (kích thước nhỏ). Ổn.
- **An toàn:** không SQL nối chuỗi từ input không tin cậy (tên DB đi qua tham số + `QUOTENAME`; mọi giá trị khác là tham số). Không hardcode secret. Connection dùng `MultipleActiveResultSets=true; encrypt=true` từ `SqlConnectionFactory`, tương thích với transaction + applock trên cùng connection. Khóa theo DB nên Gateway và Site cùng `BaseRepo` không đua nhau tạo bảng lịch sử.
- **Dễ bảo trì và đủ test:** Code gọn, tách file hợp lý. Không có unit test theo yêu cầu người dùng (chỉ verify bằng build); các hàm thuần (`SqlBatchSplitter`, `MigrationScriptLoader`) rất dễ test khi có M1. AC2-AC9 chưa verify thật (cần SQL Server), đã ghi ở test report.

<!-- TOOLING:BEGIN -->
## 2b. Phạm vi ảnh hưởng
Gần như toàn file mới; thay đổi file cũ chỉ là 1 dòng gọi trong `Gateway.Api/Program.cs` và 1 dòng `Content` trong `.csproj`. Dùng `Grep` thay CodeGraph: không có nơi nào gọi tới code mới ngoài `Program.cs`; `CommonLibs` không có file cũ nào bị sửa. Tác động hành vi: Gateway cần SQL Server truy cập được lúc khởi động, migration lỗi thì process dừng (đúng spec).
<!-- TOOLING:END -->

## 3. Đề xuất sau (minor, không chặn)
- Retry khi tạo DB đồng thời (1807/4060/911/945), nên làm ở N7-2 khi nhiều service dùng chung `BaseRepo`.
- Bỏ `GetService<SqlConnectionFactory>()` thừa trong `MigrationExtensions`.
- Xử lý riêng `OperationCanceledException` trong `ExecuteMigrationScriptAsync`.
- Ghi vào handover: admin phải tạo tay rồi gán Role (chạy `seed_admin_account.sql` cũ hoặc API); cột `FunctionId` cần mở rộng (VARCHAR(50)) để seed `AssignRolePermissions`; nên cấp mã `N` riêng.
- Chạy AC2-AC9 trên máy có SQL Server trước khi coi N7-1 hoàn tất và ghi kết quả vào test report.

VERDICT: APPROVE
