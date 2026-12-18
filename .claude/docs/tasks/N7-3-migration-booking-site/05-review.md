VERDICT: APPROVE

# N7-3 — Migration tự động cho Booking và Site · Code Review

- **Reviewer:** Claude (tự review, chế độ B) · **Ngày:** 2026-12-19 · **Vòng:** 1

## 1. Phát hiện
| Mức độ | File:dòng | Vấn đề | Gợi ý sửa |
|---|---|---|---|
| minor | `SportsBooking/Booking/Booking.Api/Migrations/V001__init_schema.sql:7-12, 114-119` | V001 giữ nguyên hai khối comment "LƯU Ý VẬN HÀNH" của script gốc. Nội dung vẫn đúng nhưng nằm trong file bất biến: sau khi áp dụng, sửa comment sẽ lệch checksum và chặn service khởi động. | Không cần sửa. Ghi lại để biết V001 không được chỉnh nữa, dù chỉ là comment. |
| minor | `04-test-report.md:11` so với `03-implementation-log.md:25` | Kích thước file V001 ghi khác nhau (14.9K và 15.2K) và số Warning cũng khác (993 và 958). Chỉ là ghi chép, không ảnh hưởng code. | Không bắt buộc. |

Không có blocker hay major.

## 2. Đánh giá theo tiêu chí
- **Đúng spec:** `git diff` chỉ có đúng 4 file sửa (+11 dòng) và 1 file mới `Migrations/V001__init_schema.sql`, khớp 5 file trong mục 3 của spec. Không đụng engine `CommonLibs`, `SQL/BaseBooking.sql` hay `appsettings`. Hai file `bash.exe.stackdump` là rác môi trường và đã bỏ qua.
- **V001 so với `BaseBooking.sql`:** đã đối chiếu từng dòng.
  - 6 bảng (FieldType, Field, PricingRule, Customer, RecurringGroup, Booking) khớp tên, cột, kiểu, NULL/NOT NULL, DEFAULT, PK, UQ, FK và CHECK `CK_Booking_CustomerOrGuest`.
  - 14 index khớp 1-1. Thứ tự tạo bảng đúng phụ thuộc khóa ngoại.
  - Không có `USE` hay `CREATE DATABASE`.
  - Không có dòng `GO` nằm trong comment hay chuỗi. `GO` chỉ đứng riêng một dòng ở cuối mỗi nhóm.
- **Idempotent, trường hợp AC4:**
  - Mỗi `CREATE TABLE` nằm sau `IF OBJECT_ID(N'dbo.X', N'U') IS NULL`, nên cả khối được bỏ qua, gồm cả constraint inline (PK/UQ/DF/FK/CK). Chạy lại trên DB đã chạy tay `BaseBooking.sql` không gây xung đột tên constraint hay mất dữ liệu.
  - Mỗi index có guard riêng theo `sys.indexes` với `object_id`, nên DB thiếu index vẫn được bổ sung.
  - Còn lại là rủi ro theo lý thuyết: DB chạy tay có schema lệch so với script (bảng đã có nhưng khác cột) sẽ không được sửa. Cách này đúng ý spec vì đó là V001 baseline, nhưng cần ghi nhận.
- **Convention SQL:** tên file `V001__init_schema.sql` đúng `V###__slug.sql`. Csproj khai `Migrations\**` với `PreserveNewest` đúng quy ước. Không có `USE`/`GO` trong comment.
- **Program.cs:**
  - Booking: `await app.RunDatabaseMigrationsAsync();` đặt ngay sau `builder.Build()` (dòng 69), trước `UseDynamicLogging` và các middleware. Top-level await, không đổi thứ tự pipeline.
  - Site: đặt sau `Build()` (dòng 87), trước khối cấu hình pipeline. Cả hai gọi trước `app.Run()`, đúng spec.
  - Có lệch nhỏ về logging: `UseDynamicLogging` chạy sau migration. Vì vậy log migration phụ thuộc cấu hình logger đã đăng ký lúc build (log từ `ILogger` vẫn ra).
- **Csproj:** Booking thêm 1 dòng vào `ItemGroup` đã có. Site thêm `ItemGroup` mới, đúng vì Site chưa có `SQL\**`.
- **Site không có file migration:** `MigrationScriptLoader.cs:20` trả mảng rỗng khi thư mục không tồn tại. Runner log "no migrations found" (`DatabaseMigrationRunner.cs:72`). Không crash. Thư mục `Migrations/` của Site không xuất hiện trong `bin` nhưng loader xử lý được.
- **Hiệu quả:** migration chạy một lần lúc khởi động. Index và guard hợp lý, không có N+1 hay async sai.
- **An toàn:** không có secret hard-code, không đọc appsettings. SQL tĩnh trong file, không nối chuỗi từ input. Runner tham số hóa `@Service` (`DatabaseMigrationRunner.cs:231,334`). Runner dùng `sp_getapplock` cho tình huống Gateway và Site cùng DB.
- **Dễ bảo trì và test:** không có test tự động mới, theo yêu cầu người dùng chỉ kiểm tra bằng build. AC1 (build 0 Error, file V001 có trong bin) đã được tester xác nhận. **AC2–AC8 chưa verify** vì cần SQL Server.

<!-- TOOLING:BEGIN -->
## 2b. Phạm vi ảnh hưởng
Không dùng CodeGraph. Thay đổi chỉ thêm một lời gọi extension method ở `Program.cs` của hai service và Content trong csproj, không đổi chữ ký hay API của code đã có, nên không có nơi gọi nào bị vỡ. Phạm vi ảnh hưởng thực tế là hành vi khởi động: cả hai service giờ chạm DB (tạo DB và `SchemaMigration` nếu thiếu) trước khi nhận request. Nếu SQL Server không kết nối được, service sẽ lỗi lúc khởi động thay vì lỗi lúc có request đầu tiên. Đây là hành vi theo thiết kế của N7-1.
<!-- TOOLING:END -->

## 3. Đề xuất sau (minor, không chặn)
- Trước khi đánh ✅ trong roadmap, chạy AC2–AC8 trên máy có SQL Server. Quan trọng nhất là AC4 (DB chạy tay `BaseBooking.sql`) và AC7 (Gateway và Site khởi động đồng thời).
- Cách tách batch của `SqlBatchSplitter` với các dòng `IF ... CREATE TABLE` chỉ kiểm chứng được khi chạy thật, vì chưa có test đơn vị cho trường hợp này.
- Coi V001 là bất biến từ nay, kể cả phần comment.

VERDICT: APPROVE
