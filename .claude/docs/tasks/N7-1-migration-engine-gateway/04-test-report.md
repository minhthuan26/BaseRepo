# N7-1 — Cơ chế migration dùng chung (CommonLibs) + áp dụng cho Gateway · Test Report

- **Ngày:** 2026-12-18 · **Vòng:** 1
- **Phạm vi verify:** theo yêu cầu người dùng, chỉ build + đối chiếu AC bằng đọc code. Không viết test, không sửa code sản phẩm. Máy hiện tại không có SQL Server nên chưa chạy thật được.

## 1. Đối chiếu tiêu chí nghiệm thu
| Tiêu chí | Cách verify | Kết quả |
|---|---|---|
| AC1 | `dotnet build BaseRepo.slnx`: 0 Error. `Gateway.Api/bin/Debug/net10.0/Migrations/` có V001, V002 | ✅ Đạt (chạy thật) |
| AC2 | Đọc code: runner tạo DB qua `master` (`QUOTENAME`, tham số hóa), tạo `SchemaMigration`, chạy V001 rồi V002. V002 seed Site `MAIN`, Role `ADMIN`, Modules, Site_Module, Screens, 38 Functions rồi `tbl_Role_Function`. Thứ tự FK Site, Module, Site_Module, Screen, Function, Role_Function đúng. Không tạo `tbl_Users`. 38 FunctionId, dài nhất 19 ký tự (`ProvisionSiteModule`, `ImportRoleFunctions`), nên không vượt VARCHAR(20). `AssignRolePermissions` đã loại | Đạt theo code; chạy thật 🔑 chưa verify |
| AC3 | V001/V002 đều có guard. Lần 2: checksum khớp nên bỏ qua, log "0 applied, N skipped". V002 dùng `NOT EXISTS`/`@SeedXxx` insert-only | Đạt theo code; chạy thật 🔑 chưa verify |
| AC4 | V001: mọi `CREATE TABLE` có `IF OBJECT_ID ... IS NULL`, mọi index có `IF NOT EXISTS` trên `sys.indexes`. V002: mọi INSERT có `NOT EXISTS`, UPDATE chỉ đổi Status khi `<> 1`. Admin không bị nhân đôi (đã có thì dò `SiteId` theo user) | Đạt theo code; chạy thật 🔑 chưa verify |
| AC5 | `ExecuteMigrationScriptAsync`: mỗi file một transaction, lỗi thì `SafeRollbackAsync` rồi ném `AppException` có `FileName`, số batch, `SqlException.Number`. Dòng lịch sử `INSERT` nằm trong cùng transaction nên không có V003 khi rollback. Exception không kèm nội dung script. `Program.cs` gọi `await` trước `app.Run()` nên fail-fast | Đạt theo code; chạy thật 🔑 chưa verify |
| AC6 | `ValidateAndSelectPendingScripts` ném `[Migration_Runner_Validate-01]` nêu `V001` và tên file khi checksum lệch (trước khi chạy file nào) | Đạt theo code; chạy thật 🔑 chưa verify |
| AC7 | Loader: regex `^V(\d{3})__([a-z0-9_]+)\.sql$` (lỗi `Load-01` nêu tên file), kiểm trùng số (`Load-02` nêu cả 2 file). `v3_abc.sql` không khớp regex nên bị chặn | Đạt theo code; chạy thật 🔑 chưa verify |
| AC8 | `sp_getapplock` Exclusive, Session, timeout 60s, trên 1 connection dùng suốt lượt; lấy lock xong mới tạo `SchemaMigration` và đọc lịch sử. Nhả lock trong `finally`. Race `CREATE DATABASE` xử lý lỗi 1801 | Đạt theo code (xem rủi ro R2); chạy thật 🔑 chưa verify |
| AC9 | Lỗi 262/229/230/297/916/15247 khi tạo DB được map sang `[Migration_Runner_EnsureDatabaseExistsAsync-01] Insufficient SQL permissions to CREATE DATABASE ...` | Đạt theo code; chạy thật 🔑 chưa verify |
| AC10 | Runner dùng `SqlConnection` trực tiếp, không đi qua `SqlLoggingHelper`. Log chỉ có Service, Version, FileName, Ms, số lượng, tên DB. Không log `Content`, chuỗi kết nối hay mật khẩu. V002 không chứa mật khẩu. Thông báo lỗi chỉ kèm `SqlException.Message` | Đạt theo code (soát log thật 🔑 chưa làm) |
| AC11 | Loader: `File.ReadAllText(UTF8)`, `TrimStart('﻿')`, `\r\n`→`\n`, `\r`→`\n`, rồi SHA-256 hex. Checksum tính trên nội dung đã chuẩn hóa nên CRLF/LF và BOM không ảnh hưởng | Đạt theo code |

## 2. Kết quả chạy
- Lệnh: `dotnet build BaseRepo.slnx`
- Kết quả: **0 Error**, 918 Warning (toàn bộ là nullable CS8618 và cảnh báo NU1903 có sẵn từ trước). Không thấy warning mới từ `CommonLibs/Migrations/*` hay `Gateway.Api/Program.cs` trong phần output đã xem. Chưa lọc riêng theo từng file.
- Không chạy `dotnet test` (người dùng yêu cầu chỉ build, dự án chưa có test project cho phần này).
- Tổng test: 0 · Đạt: 0 · Lỗi: 0 · Bỏ qua: 0.

## 3. Test mới đã thêm
- Không thêm (theo yêu cầu người dùng).

## 4. Chưa verify được 🔑 (cần SQL Server)
AC2 đến AC9 cần chạy thật. AC10 cần soát log thật. Bước kiểm tay theo mục 8/9 của spec, kết quả ghi vào `05-test-report.md` như spec đã nêu.

## 5. Rủi ro/ghi chú phát hiện khi đọc code (không làm FAIL)
- R1. Chỉ lỗi 1801 được bỏ qua khi tạo DB đồng thời. Lỗi 1807 ("không lấy được exclusive lock trên model") có thể xảy ra khi 2 process cùng `CREATE DATABASE` (AC8) và sẽ làm process sau dừng. Cần thử thật ở AC8.
- R2. `ExecuteMigrationScriptAsync` chỉ bắt `SqlException` và `Exception` không phải `AppException`, nên hợp lệ. Nếu rollback thất bại thì chỉ cảnh báo, ổn.
- R3. `AssignRolePermissions` (21 ký tự) chưa được seed vì `FunctionId` VARCHAR(20). Đã ghi ở implementation log, cần mã `N` riêng để mở rộng cột.
- R4. `.gitignore` bị sửa ngoài danh sách spec (người dùng đã chọn giữ).

## 6. Lỗi (nếu có)
Không có AC "Không đạt", không có lỗi build.

VERDICT: PASS
