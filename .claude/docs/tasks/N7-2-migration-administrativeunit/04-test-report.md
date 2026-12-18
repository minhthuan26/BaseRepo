# N7-2 — Migration tự động cho AdministrativeUnit · Test Report

- **Ngày:** 2026-12-18 · **Vòng:** 1
- **Phạm vi verify:** theo yêu cầu người dùng, chỉ build + đối chiếu AC bằng đọc code/SQL (kèm 1 script đọc file để kiểm AC6). Không viết test, không sửa code sản phẩm, không chạy service, không kết nối DB. Máy hiện tại không có SQL Server.

## 1. Đối chiếu tiêu chí nghiệm thu
| Tiêu chí | Cách verify | Kết quả |
|---|---|---|
| AC1 | `dotnet build BaseRepo.slnx`: 0 Error. `AdministrativeUnit.Api/bin/Debug/net10.0/Migrations/` có `V001__init_schema.sql` và `V002__seed_administrative_unit.sql` | Đạt (chạy thật) |
| AC2 | `Program.cs` có `using CommonLibs.Migrations;` và `await app.RunDatabaseMigrationsAsync();` ngay sau `Build()`, trước `Run()`. csproj có `Migrations\**` copy ra output. V001 tạo `Province`/`Ward`, V002 seed 34 Province và 3321 Ward (script đếm: 34 Code duy nhất, 3321 Code duy nhất). Runner tạo DB và `SchemaMigration` (đã review ở N7-1) | Đạt theo code; chạy thật 🔑 chưa verify |
| AC3 | V001/V002 đều idempotent. Lần 2 checksum khớp nên engine bỏ qua cả 2 file (log "0 applied, 2 skipped" do engine N7-1) | Đạt theo code; chạy thật 🔑 chưa verify |
| AC4 | V001: `CREATE TABLE` bọc `IF OBJECT_ID(N'dbo.Province'/N'dbo.Ward', N'U') IS NULL`, mọi index bọc `IF NOT EXISTS ... sys.indexes`. V002: INSERT Province/Ward đều `WHERE NOT EXISTS (... existing.[Code] = s.[Code])` nên DB đã seed tay không bị trùng `Code` (UQ không bị vi phạm) | Đạt theo code; chạy thật 🔑 chưa verify |
| AC5 | V002 chỉ có `INSERT ... WHERE NOT EXISTS`, không UPDATE/DELETE/MERGE/TRUNCATE nên hàng đã có (kể cả sửa tay `Name`) giữ nguyên. Lưu ý: file đã áp dụng sẽ bị bỏ qua theo checksum, nên giá trị sửa tay cũng không bị đụng | Đạt theo code; chạy thật 🔑 chưa verify |
| AC6 | Script Python đọc V002: 34 Province, 3321 Ward, 3321 Code Ward duy nhất, **0 Ward có `ProvinceCode` không thuộc 34 Province**. Thứ tự: INSERT Province (dòng 54) trước INSERT Ward (dòng 3409) | Đạt (kiểm bằng dữ liệu trong file); kiểm `LEFT JOIN` trên DB 🔑 chưa chạy |
| AC7 | Dữ liệu nhúng vào biến bảng (`@SeedWards` 7 câu INSERT, mỗi câu khoảng 500 dòng, trong giới hạn 1000 hàng của `VALUES`) rồi 1 câu INSERT-SELECT. Không `BULK INSERT`, không staging. Quy mô nhỏ so với timeout 300s, nhưng chưa có số ms thật | Đạt theo code; chạy thật 🔑 chưa verify (cần số ms từ log) |

### Kiểm tra ràng buộc khác từ spec
- Không có `USE`, `CREATE DATABASE`, `BULK INSERT`, bảng staging/`#temp` dạng lệnh trong V001/V002 (chữ "USE" chỉ xuất hiện trong comment khối ở đầu V002, đúng quy tắc không GO trong comment nhiều dòng; comment không có dòng `GO`).
- V002 có đúng 2 dòng `GO` (dòng 60 và 3415). `DECLARE @SeedWards` (dòng 65) và mọi INSERT dùng nó (dòng 74 đến 3409) cùng một batch, không có `GO` xen giữa. `@SeedProvinces` cũng khai báo và dùng trong cùng batch trước GO đầu.
- V001: `IF OBJECT_ID ... IS NULL` và `CREATE TABLE` nằm cùng batch, `GO` chỉ sau câu CREATE.
- Tên file đúng `V###__slug.sql`. Chỉ 2 file sản phẩm sửa (`Program.cs`, csproj) cộng 2 file migration, đúng danh sách spec.

## 2. Kết quả chạy
- Lệnh: `dotnet build BaseRepo.slnx`
- Kết quả: **0 Error**, 941 Warning (nullable, ASP0014, NU1903 có sẵn từ trước; chưa lọc riêng theo file mới).
- Không chạy `dotnet test` (người dùng yêu cầu chỉ build). Tổng test: 0 · Đạt: 0 · Lỗi: 0 · Bỏ qua: 0.

## 3. Test mới đã thêm
Không thêm (theo yêu cầu người dùng).

## 4. Chưa verify được 🔑 (cần SQL Server)
AC2, AC3, AC4, AC5, AC7 và phần `LEFT JOIN` của AC6 cần chạy thật; kết quả ghi vào `05-test-report.md` như spec nêu.

## 5. Rủi ro/ghi chú
- R1. Khác seed gốc: seed gốc bỏ qua khi bảng đã có dữ liệu bất kỳ, V002 bổ sung hàng thiếu theo `Code`. Đây là đúng spec.
- R2. Cột `Type` của Province/Ward nhúng sẵn; implementation log nói đã đối chiếu 3321/3321 với seed gốc, chưa kiểm lại độc lập ở vòng này (ngoài phạm vi AC).

## 6. Lỗi (nếu có)
Không có AC "Không đạt", không có lỗi build.

VERDICT: PASS
