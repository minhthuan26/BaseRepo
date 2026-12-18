# N7-2 — Migration tự động cho AdministrativeUnit · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt (2026-12-18)
- **Phụ thuộc:** N7-1 (phải xong, build xanh, review APPROVE trước khi làm). Quy ước chung: [N7-1](../N7-1-migration-engine-gateway/02-coding-spec.md) mục 1.
- **Yêu cầu gốc:** [../N7-migration-database-tu-dong/01-requirement.md](../N7-migration-database-tu-dong/01-requirement.md) (R8, R9, câu hỏi 5)

## 1. Phạm vi
Nối `AdministrativeUnit` vào cơ chế migration của N7-1: thêm lời gọi trong `Program.cs`, khai báo thư mục `Migrations/` trong csproj, viết `V001` (schema Province/Ward, idempotent) và `V002` (seed ~34 Province / 3321 Ward, idempotent). DB `AdministrativeUnit` trống thì service khởi động lên là có đủ bảng và dữ liệu.

## 2. Ngoài phạm vi
- Sửa engine ở `CommonLibs` (nếu phát hiện lỗi engine, báo lại để mở lại N7-1, không tự sửa).
- Sửa/xóa `SQL/BaseAdministrativeUnit.sql`, `SQL/seed_administrative_unit.sql`, `SQL/README.md` (giữ nguyên).
- Logic nghiệp vụ Province/Ward, template import (M5).

<!-- TOOLING:BEGIN -->
## 2b. Phân tích ảnh hưởng
Không dùng CodeGraph: file SQL mới + 1 dòng `Program.cs` (`Build()` dòng 91, `Run()` dòng 123) + 1 dòng csproj. Coder phải đọc `SQL/seed_administrative_unit.sql` (~3321 dòng) và `SQL/README.md` (pipeline `01`–`05`, bảng staging) để biết seed có phụ thuộc bảng staging, `BULK INSERT` từ đường dẫn file, `USE` hay `GO` hay không.

| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `AdministrativeUnit.Api/Program.cs` | Thêm bước chạm DB trước `Run()` | Có |
| `AdministrativeUnit.Api.csproj` | Content `Migrations\**` | Có |
| Bảng `Province`, `Ward` | Seed idempotent không được nhân đôi hay ghi đè dữ liệu đã có | Có, theo AC |
<!-- TOOLING:END -->

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung thay đổi |
|---|---|---|
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Program.cs` | Sửa | Thêm `await app.RunDatabaseMigrationsAsync();` ngay sau `var app = builder.Build();` (cần `using CommonLibs.Migrations;`) |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/AdministrativeUnit.Api.csproj` | Sửa | Thêm `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />` cạnh dòng `SQL\**` |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Migrations/V001__init_schema.sql` | Tạo | Tương đương `SQL/BaseAdministrativeUnit.sql`, bỏ `USE`, idempotent |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Migrations/V002__seed_administrative_unit.sql` | Tạo | Tương đương `SQL/seed_administrative_unit.sql`, tự chứa, idempotent |

> Coder không được sửa file ngoài danh sách này nếu chưa báo lại. **Không** đọc/sửa `appsettings.json`.

## 4. Thay đổi cơ sở dữ liệu
- **V001:** giữ nguyên tên bảng/cột/kiểu như script gốc (`Province`/`Ward`, `AutoId BIGINT IDENTITY(1,1)` PK, `Code` UNIQUE). Bọc `CREATE TABLE` bằng `IF OBJECT_ID(N'dbo.Province', N'U') IS NULL` (tương tự `Ward`); constraint/index rời bọc kiểm tra `sys.objects`/`sys.indexes`. Không `USE`, không `CREATE DATABASE`.
- **V002:** seed theo kiểu **chỉ thêm, không ghi đè**: hàng nào có `Code` chưa tồn tại thì mới `INSERT` (`INSERT … SELECT … WHERE NOT EXISTS` qua bảng giá trị `VALUES`, hoặc `MERGE … WHEN NOT MATCHED`); hàng đã có thì giữ nguyên, kể cả đã bị sửa tay. Province trước, Ward sau (Ward tham chiếu `ProvinceCode`). Phải **tự chứa**: không phụ thuộc bảng staging còn sót lại, không `BULK INSERT` từ đường dẫn file, không gọi script `01`–`05`. Nếu seed gốc không chuyển được sang dạng này, báo lại trước khi viết lại cách khác.
- Không sửa dữ liệu hay script đã chạy; chỉ thêm file mới.

## 5. API / giao diện
Không có API/UI mới. Hành vi khởi động: service chạy migration trước khi nhận request.

## 6. Tên theo convention
`V001__init_schema.sql`, `V002__seed_administrative_unit.sql` (R10). Tên bảng giữ `Province`, `Ward` (PascalCase, số ít, không tiền tố — đúng `convention-sql.md`).

## 7. Luồng xử lý dự kiến
`Program.cs` → `RunDatabaseMigrationsAsync()` (N7-1) → DB `AdministrativeUnit` (tạo nếu thiếu) → áp V001, V002 nếu chưa có trong `SchemaMigration` với `Service = AdministrativeUnit` → `app.Run()`.

## 8. Tiêu chí nghiệm thu
Verify chạy thật cần SQL Server 🔑; ghi kết quả vào `05-test-report.md`.

| # | Tiêu chí (kiểm tra được) | Loại test |
|---|---|---|
| AC1 | `dotnet build BaseRepo.slnx` 0 Error; `bin/.../Migrations/` của AdministrativeUnit.Api chứa V001, V002 | Build |
| AC2 | DB `AdministrativeUnit` chưa tồn tại → chạy service: DB tạo, `Province` = 34 dòng, `Ward` = 3321 dòng, `SchemaMigration` có 2 dòng (Service=`AdministrativeUnit`) | Thủ công 🔑 |
| AC3 | Khởi động lần 2: log "0 applied, 2 skipped", số dòng `Province`/`Ward` không đổi | Thủ công 🔑 |
| AC4 | DB đã chạy tay `BaseAdministrativeUnit.sql` + seed trước đó (chưa có `SchemaMigration`) → chạy service: không lỗi, vẫn 34/3321 dòng, không trùng `Code`, `SchemaMigration` có V001, V002 | Thủ công 🔑 |
| AC5 | Sửa tay `Name` của 1 Province rồi khởi động lại trên DB đã seed → giá trị sửa tay còn nguyên | Thủ công 🔑 |
| AC6 | Một Ward bất kỳ có `ProvinceCode` trỏ đúng Province tồn tại (kiểm tra bằng `LEFT JOIN`, 0 Ward mồ côi) | Thủ công 🔑 |
| AC7 | Thời gian chạy V002 trên DB trống nằm trong timeout 300s của runner (ghi lại số ms từ log) | Thủ công 🔑 |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx`. Chạy thật: `dotnet run --project Base/AdministrativeUnit/AdministrativeUnit.Api` trên máy có SQL Server, đối chiếu bằng `SELECT COUNT(*)` và bảng `SchemaMigration`.
