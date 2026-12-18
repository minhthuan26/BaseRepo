# N7-3 — Migration tự động cho Booking và Site · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt (2026-12-18)
- **Phụ thuộc:** N7-1 (phải xong trước). Quy ước chung: [N7-1](../N7-1-migration-engine-gateway/02-coding-spec.md) mục 1.
- **Yêu cầu gốc:** [../N7-migration-database-tu-dong/01-requirement.md](../N7-migration-database-tu-dong/01-requirement.md) (R5, R8, câu hỏi 1)

## 1. Phạm vi
- **Booking:** nối vào cơ chế migration, viết `V001` (schema từ `BaseBooking.sql`, idempotent).
- **Site:** nối vào cơ chế migration, tự migrate của riêng Site, **không chờ Gateway**. Site chưa có file migration nào (bảng Site nằm trong V001 của Gateway); thư mục `Migrations/` ban đầu không có file.
- Đây là chỗ verify tình huống **Gateway và Site cùng DB `BaseRepo`** khởi động đồng thời.

## 2. Ngoài phạm vi
- Sửa engine `CommonLibs`; sửa/xóa `Booking.Api/SQL/BaseBooking.sql`.
- Seed `Function`/`Role_Function` cho Booking (M14).
- Tách bảng Site khỏi V001 của Gateway.

<!-- TOOLING:BEGIN -->
## 2b. Phân tích ảnh hưởng
Không dùng CodeGraph. `Site.Api/Program.cs`: `Build()` dòng 91, `Run()` dòng 123. `Booking.Api/Program.cs`: `Build()` dòng 66, `Run()` dòng 89. `Site.Api.csproj` chưa có Content `SQL\**`, chỉ thêm dòng `Migrations\**`.

| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `Booking.Api/Program.cs`, `Site.Api/Program.cs` | Thêm bước chạm DB trước `Run()` | Có |
| Hai file `.Api.csproj` | Content `Migrations\**` | Có |
| DB `BaseRepo` | Dùng chung Gateway + Site; lịch sử tách theo cột `Service` | Có, theo AC |
<!-- TOOLING:END -->

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung thay đổi |
|---|---|---|
| `SportsBooking/Booking/Booking.Api/Program.cs` | Sửa | Thêm `await app.RunDatabaseMigrationsAsync();` sau `var app = builder.Build();` (+ `using CommonLibs.Migrations;`) |
| `SportsBooking/Booking/Booking.Api/Booking.Api.csproj` | Sửa | Thêm Content `Migrations\**` |
| `SportsBooking/Booking/Booking.Api/Migrations/V001__init_schema.sql` | Tạo | Tương đương `SQL/BaseBooking.sql`, bỏ `USE`, idempotent |
| `Base/Site/Site.Api/Program.cs` | Sửa | Thêm `await app.RunDatabaseMigrationsAsync();` sau `var app = builder.Build();` (+ using) |
| `Base/Site/Site.Api/Site.Api.csproj` | Sửa | Thêm Content `Migrations\**` |

> Coder không được sửa file ngoài danh sách này nếu chưa báo lại. **Không** đọc/sửa `appsettings.json`.

## 4. Thay đổi cơ sở dữ liệu
- **Booking V001:** giữ nguyên tên bảng/cột/kiểu của `BaseBooking.sql` (gồm FieldType, Field, PricingRule, Customer, RecurringGroup, Booking… đúng những bảng script gốc có). Bọc từng `CREATE TABLE` bằng `IF OBJECT_ID(...) IS NULL`; index/constraint rời bọc kiểm tra `sys.indexes`/`sys.objects`; thứ tự theo phụ thuộc khóa ngoại. Không `USE`, không `CREATE DATABASE`.
- **Site:** không có script. Dùng lịch sử riêng `Service = Site`; số phiên bản độc lập với Gateway (Site `V001` sau này không đụng Gateway `V001`).

## 5. API / giao diện
Không có API/UI mới. Hành vi khởi động: cả hai service chạy migration trước khi nhận request.

## 6. Tên theo convention
`V001__init_schema.sql` (R10). Tên bảng Booking giữ như script gốc (PascalCase, số ít, không tiền tố).

## 7. Luồng xử lý dự kiến
Booking: `Program.cs` → runner → DB `Booking` (tạo nếu thiếu) → V001. Site: `Program.cs` → runner → DB `BaseRepo` (tạo nếu thiếu, dùng chung khóa `sp_getapplock` với Gateway) → thư mục rỗng/không có → log "no migrations" → `Run()`.

## 8. Tiêu chí nghiệm thu
Verify chạy thật cần SQL Server 🔑; ghi kết quả vào `05-test-report.md`.

| # | Tiêu chí (kiểm tra được) | Loại test |
|---|---|---|
| AC1 | `dotnet build BaseRepo.slnx` 0 Error; `bin/.../Migrations/V001__init_schema.sql` có ở Booking.Api | Build |
| AC2 | DB `Booking` chưa tồn tại → chạy Booking: DB tạo, đủ bảng như `BaseBooking.sql`, `SchemaMigration` có 1 dòng (Service=`Booking`, Version=1) | Thủ công 🔑 |
| AC3 | Booking khởi động lần 2: log "0 applied, 1 skipped", không đổi gì | Thủ công 🔑 |
| AC4 | DB `Booking` đã chạy tay `BaseBooking.sql` (chưa có `SchemaMigration`) → chạy Booking: không lỗi, dữ liệu cũ nguyên, `SchemaMigration` có V001 | Thủ công 🔑 |
| AC5 | `BaseRepo` đã được Gateway migrate → chạy Site: lên bình thường, log "no migrations", `SchemaMigration` **không** có dòng `Service=Site` | Thủ công 🔑 |
| AC6 | `BaseRepo` trống, chạy **Site trước**: Site lên (tạo DB + `SchemaMigration`), sau đó chạy Gateway: V001, V002 áp dụng bình thường, API Site dùng được | Thủ công 🔑 |
| AC7 | `BaseRepo` trống, chạy Gateway và Site **cùng lúc**: cả hai lên, `SchemaMigration` có đúng 2 dòng `Gateway` (V001, V002), không lỗi khóa/trùng khóa chính | Thủ công 🔑 |
| AC8 | Tạm thêm `Site.Api/Migrations/V001__probe.sql` (chỉ tạo 1 bảng thử): Site áp dụng 1 lần dưới `Service=Site`, dòng `Gateway` V001 không bị đụng; sau đó xóa file thử và bảng thử (chỉ để test, không commit) | Thủ công 🔑 |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx`. Chạy thật: `dotnet run --project SportsBooking/Booking/Booking.Api`, `dotnet run --project Base/Site/Site.Api`, `dotnet run --project Base/Gateway/Gateway.Api` trên máy có SQL Server; đối chiếu `SchemaMigration` bằng SSMS/`sqlcmd`.
