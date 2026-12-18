# N7-2 — Migration tự động cho AdministrativeUnit · Code Review

- **Reviewer:** Claude (tự review, chế độ B) · **Ngày:** 2026-12-18 · **Vòng:** 1
- Phương pháp: đọc diff `Program.cs`/`.csproj`, đọc toàn bộ V001, đọc phần đầu/cuối V002, kiểm bằng script (đếm Code, đối chiếu ProvinceCode, vị trí `GO`), đối chiếu với `SQL/BaseAdministrativeUnit.sql` và `SQL/seed_administrative_unit.sql`. Không chạy được SQL Server nên rủi ro runtime chỉ là nhận định từ code.

## 1. Phát hiện
| Mức độ | File:dòng | Vấn đề | Gợi ý sửa |
|---|---|---|---|
| minor | `Migrations/V002__seed_administrative_unit.sql:1-5` | Block comment nhiều dòng đầu file có chứa chữ "USE" (trong câu "bỏ USE, không bảng staging"). Runner chỉ tách theo dòng chỉ chứa `GO` nên không lỗi (đã kiểm: block comment không có dòng `GO`). Chỉ lưu ý vì convention cấm `USE` trong Migrations, dễ bị grep tự động báo nhầm. | Không cần sửa (sửa file lúc này vô hại vì chưa áp dụng, nhưng không đáng). Ghi nhận. |
| minor | `V002` (toàn file) | Seed chỉ chạy một lần theo checksum. DB đã áp dụng V002 mà sau này dữ liệu hành chính đổi thì phải thêm `V003`, không sửa V002. Đúng thiết kế, nhắc để handover ghi rõ. | Ghi vào handover. |
| minor | `V002:54-59, 3409-3414` | Khác seed gốc: seed gốc không ghi `CreatedBy`, V002 cũng không ghi (khớp). `SYSDATETIME()` khớp bản gốc. Không phải hồi quy. | Không cần sửa. |

Không có `blocker` hay `major`.

## 2. Đánh giá theo tiêu chí
- **Đúng spec:** Chỉ đúng 4 file trong spec mục 3 (`Program.cs`, `.csproj`, V001, V002). `SQL/` và `CommonLibs` không bị sửa (`git status` sạch ở 2 chỗ này). `Program.cs`: thêm `using CommonLibs.Migrations;` và `await app.RunDatabaseMigrationsAsync();` ngay sau `Build()`, trước pipeline/`Run()`. `.csproj`: thêm `Migrations\**` copy ra output.
  - V001 so với `BaseAdministrativeUnit.sql`: bảng/cột/kiểu/NULL/default/PK/UQ/index khớp từng dòng; chỉ bỏ `USE`, bọc `IF OBJECT_ID(...) IS NULL` cho 2 `CREATE TABLE` và `IF NOT EXISTS (sys.indexes)` cho 3 index. `IF` và câu `CREATE` nằm cùng batch, `GO` chỉ sau câu CREATE. Idempotent.
  - V002: insert-only (`INSERT ... SELECT ... WHERE NOT EXISTS` theo `Code`), không UPDATE/DELETE/MERGE/TRUNCATE, không `BULK INSERT`, không staging/temp table, không `USE`/`CREATE DATABASE`. Tự chứa. Kiểm bằng script: 34 Province (34 Code duy nhất), 3321 Ward (3321 Code duy nhất, nên PK của biến bảng không vỡ), 0 Ward có `ProvinceCode` ngoài 34 Province. Số dòng khớp `seed_administrative_unit.sql`.
  - `GO` chỉ ở dòng 60 và 3415. `DECLARE @SeedWards` (dòng 65) và `INSERT` dùng nó (dòng 74 đến 3409) cùng một batch. `@SeedProvinces` cũng cùng batch với INSERT dùng nó. Province được insert trước Ward.
  - Mỗi câu `INSERT ... VALUES` của `@SeedWards` khoảng 500 dòng (7 câu), dưới giới hạn 1000 hàng của SQL Server.
- **Đúng convention:** Tên file khớp `V###__slug.sql`. Tên bảng PascalCase số ít không tiền tố, PK `AutoId`, UQ `UQ_<Bảng>_<Cột>`, index `IX_...` đúng `convention-sql.md`. File mới nằm trong `Migrations/` và `.csproj` khai đúng. Không đổi tên/xóa file public API.
- **Hiệu quả:** Chạy một lần lúc khởi động. Insert theo tập (set-based), `NOT EXISTS` dùng UQ index trên `Code` nên không quét bảng. Ước lượng nhỏ so với timeout 300s của runner (số ms thật chưa có, AC7).
- **An toàn:** Không secret, không dữ liệu nhạy cảm, không nối chuỗi SQL từ input. Seed chỉ là dữ liệu hành chính công khai.
- **Dễ bảo trì và đủ test:** File seed lớn (khoảng 3400 dòng, 239 KB) nhưng là dữ liệu thuần, không trùng logic. Không có nội dung thừa. Theo yêu cầu người dùng chỉ verify bằng build (0 Error, bin có đủ V001/V002).
  - Rủi ro chưa verify (🔑, chấp nhận được, không chặn): AC2 (DB trống), AC3 (lần chạy 2 bỏ qua), AC4 (DB đã chạy tay script cũ nhưng chưa có `SchemaMigration`), AC5, AC7 (thời gian thật), kiểm `LEFT JOIN` ở AC6. Rủi ro lớn nhất thực tế là AC4: nếu DB cũ có cột/kiểu khác schema hiện tại thì V001 bỏ qua `CREATE` nhưng V002 có thể lỗi; với DB tạo từ script hiện tại thì ổn. Ngoài ra, nếu DB cũ từng ở schema PK `Code` (trước khi sửa thành `AutoId`) thì `Code` vẫn UNIQUE/PK nên V002 vẫn insert được, nhưng V001 sẽ không sửa schema (đúng phạm vi).

<!-- TOOLING:BEGIN -->
## 2b. Phạm vi ảnh hưởng
Không dùng CodeGraph. Thay đổi file cũ chỉ là 1 dòng gọi trong `AdministrativeUnit.Api/Program.cs` và 1 dòng `Content` trong `.csproj`; không có nơi nào khác gọi tới. Tác động hành vi: service cần SQL Server truy cập được lúc khởi động, migration lỗi thì process dừng (đúng thiết kế N7-1). Các minor của N7-1 (retry khi tạo DB đồng thời) vẫn còn nguyên, chưa xử lý ở N7-2.
<!-- TOOLING:END -->

## 3. Đề xuất sau (minor, không chặn)
- Chạy AC2 đến AC7 trên máy có SQL Server, ghi số ms của V002 từ log.
- Handover: ghi rõ dữ liệu hành chính đổi sau này phải thêm `V003`, không sửa V002.
- `bash.exe.stackdump` ở thư mục gốc là file rác (chưa tracked), không đưa vào commit.

VERDICT: APPROVE
