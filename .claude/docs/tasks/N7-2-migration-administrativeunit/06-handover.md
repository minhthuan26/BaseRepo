# N7-2 — Migration tự động cho AdministrativeUnit · Bàn giao

- **Ngày:** 2026-12-18 · **Trạng thái:** 🟡 một phần (code + build + review xong; **chưa chạy thật trên SQL Server**) · **Sprint:** —

## 1. Tóm tắt
Khi service `AdministrativeUnit` khởi động, nó tự tạo DB `AdministrativeUnit` nếu chưa có, tạo bảng `Province`/`Ward` và nạp đủ 34 tỉnh/thành, 3321 phường/xã. Việc này dùng engine migration của N7-1 (`CommonLibs/Migrations`), nên N7-2 chỉ thêm 1 dòng gọi, 1 dòng csproj và 2 file `V###__*.sql`. Lần khởi động sau, 2 file đã có trong bảng `SchemaMigration` nên bị bỏ qua. Không còn phải chạy tay `BaseAdministrativeUnit.sql` rồi `seed_administrative_unit.sql`.

Thuật ngữ: **migration** = một file `V###__slug.sql` chạy đúng một lần; **idempotent** = chạy lại không lỗi, không nhân đôi dữ liệu; **insert-only** = chỉ thêm hàng chưa có theo `Code`, không bao giờ ghi đè hàng đã có.

## 2. Giải thích luồng xử lý
Điểm vào: `Base/AdministrativeUnit/AdministrativeUnit.Api/Program.cs:94` gọi `await app.RunDatabaseMigrationsAsync();` ngay sau `var app = builder.Build();` (dòng 92), trước pipeline và `app.Run()`.

```
Program.cs:94 → RunDatabaseMigrationsAsync (CommonLibs, N7-1)
   │  Service = Application:ApplicationId của AdministrativeUnit; thư mục = {BaseDirectory}/Migrations
   ▼
DatabaseMigrationRunner: tạo DB nếu thiếu → khóa sp_getapplock → bảng SchemaMigration
   → V001__init_schema.sql           (chưa có trong lịch sử → chạy trong 1 transaction)
   → V002__seed_administrative_unit.sql (chạy sau V001, transaction riêng)
   → ghi 2 dòng SchemaMigration (Service = AdministrativeUnit) → nhả khóa → app.Run()
```

- **V001** (`Migrations/V001__init_schema.sql`): `CREATE TABLE` `Province` và `Ward` bọc `IF OBJECT_ID(N'dbo.X', N'U') IS NULL`; các index bọc `IF NOT EXISTS (... sys.indexes ...)`. Cấu trúc giữ y như `SQL/BaseAdministrativeUnit.sql` (`AutoId BIGINT IDENTITY` là PK, `Code` là UNIQUE). Bỏ `USE`.
- **V002** (`Migrations/V002__seed_administrative_unit.sql`): hai batch, ngăn bằng `GO` ở dòng 60 và 3415.
  - Batch 1: biến bảng `@SeedProvinces` (34 dòng) → `INSERT INTO Province ... WHERE NOT EXISTS (Code)`.
  - Batch 2: biến bảng `@SeedWards` (3321 dòng, 7 câu `INSERT ... VALUES` mỗi câu ≤500 dòng, dưới giới hạn 1000 của SQL Server) → `INSERT INTO Ward ... WHERE NOT EXISTS (Code)`. Province đứng trước Ward vì Ward tham chiếu `ProvinceCode`.
  - Không `UPDATE`/`DELETE`/`MERGE`, không bảng staging, không `BULK INSERT`, không `USE`. Hàng đã có (kể cả bị sửa tay) được giữ nguyên.
- Chỗ chạm DB: master (tạo DB), `dbo.SchemaMigration`, `dbo.Province`, `dbo.Ward`. Không có validate đầu vào hay kiểm tra quyền người dùng (đây là bước khởi động). Xử lý lỗi do engine N7-1: `AppException` mã `[Migration_Runner_*]`, lỗi thì service không lên (fail-fast).
- csproj: `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />` để file `.sql` được chép ra `bin/` (file `.sql` không tự được chép).

## 3. File đã thay đổi
| Đường dẫn | Vai trò |
|---|---|
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Program.cs` | `using CommonLibs.Migrations;` + gọi migration trước `app.Run()` |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/AdministrativeUnit.Api.csproj` | Chép `Migrations\**` ra output |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Migrations/V001__init_schema.sql` | Schema Province/Ward idempotent |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Migrations/V002__seed_administrative_unit.sql` | Seed 34 Province + 3321 Ward, insert-only, tự chứa |
| `.claude/docs/tasks/N7-2-.../02-coding-spec.md`, `N7-3-.../02-coding-spec.md` | Đổi trạng thái duyệt thành ✅ (2026-12-18) theo lệnh người dùng "duyệt toàn bộ N7" |

Không đổi: `CommonLibs/**`, `SQL/*` của AdministrativeUnit (giữ để tham chiếu), `appsettings.json`.

## 4. Thay đổi DB
Hai script mới ở trên, **tự chạy khi service khởi động**, không cần chạy tay. Script cũ trong `SQL/` giữ nguyên, không còn là đường cài đặt chính. Không sửa script đã chạy.

## 5. Cách chạy và kiểm tra
- Build: `dotnet build BaseRepo.slnx` → **0 Error** (941 warning có sẵn). `Base/AdministrativeUnit/AdministrativeUnit.Api/bin/Debug/net10.0/Migrations/` có V001 (3.7K) và V002 (238.7K).
- Đối chiếu dữ liệu (làm bằng script đọc file, không cần DB): 3321/3321 Ward của V002 trùng seed gốc ở `Code`, `Name`, `Type`, `NameWithType`, `ProvinceCode`, `Slug`; 0 `Code` trùng; 34 Province; 0 Ward mồ côi.
- **Kiểm tra thủ công cần SQL Server (chưa làm):** `dotnet run --project Base/AdministrativeUnit/AdministrativeUnit.Api`, rồi `SELECT COUNT(*)` của `Province`/`Ward` và xem bảng `SchemaMigration`. Xem AC2–AC7 trong spec.

## 6. Kết quả kiểm chứng
- Test: **PASS** theo yêu cầu "chỉ test bằng build" — AC1 đạt thật, AC2–AC7 đạt theo đọc code (xem `04-test-report.md`). Không viết unit test.
- Review: **APPROVE** vòng 1, không blocker/major, 3 minor (xem `05-review.md`).
- Code do Antigravity viết (yêu cầu model `gemini-4-hydrogen-medium`; MCP có cảnh báo không tìm thấy tên model nên chưa chắc đã dùng đúng model). 1 vòng, không phải sửa.

## 7. Rủi ro và lưu ý
- **Chưa chạy thật** AC2, AC3, AC4, AC5, AC7 và phần `LEFT JOIN` của AC6. Vì vậy chưa đánh ✅.
- **Rủi ro lớn nhất — AC4:** DB đã chạy tay script cũ nhưng schema lệch bản hiện tại (ví dụ thiếu cột). V001 bỏ qua `CREATE TABLE` vì bảng đã tồn tại, nên V002 có thể lỗi khi `INSERT`. Với DB tạo từ script hiện tại thì ổn. Lỗi sẽ làm service không khởi động (fail-fast), không hỏng dữ liệu vì mỗi file chạy trong transaction.
- Seed khác bản gốc về ngữ nghĩa: bản gốc bỏ qua cả bảng nếu bảng đã có dữ liệu, bản mới bổ sung các `Code` còn thiếu.
- **Dữ liệu hành chính đổi sau này phải thêm `V003`, không sửa V002** (engine kiểm checksum, sửa file đã áp dụng sẽ làm service không lên).
- Chưa xử lý các minor của N7-1 (ví dụ retry khi nhiều service tạo DB đồng thời).
- File `bash.exe.stackdump` ở thư mục gốc repo là file rác (chưa theo dõi bởi git), không nên đưa vào commit.

## 8. Việc tồn đọng / đề xuất tiếp theo
- 🔑 Verify runtime N7-2 trên máy có SQL Server (AC2–AC7), kết hợp với verify N7-1.
- N7-3 (Booking + Site): spec đã duyệt, chưa làm.
- Khi cả N7 xong và verify, M13 (chạy SQL + seed AdministrativeUnit bằng tay) có thể thu hẹp thành chỉ test API.

## 9. Liên kết
- Yêu cầu: `../N7-migration-database-tu-dong/01-requirement.md` · Spec: `02-coding-spec.md` · Log: `03-implementation-log.md` · Test: `04-test-report.md` · Review: `05-review.md`
- Phụ thuộc: `../N7-1-migration-engine-gateway/06-handover.md`
