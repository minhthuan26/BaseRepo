VERDICT: PASS (chỉ phần build/đọc code; AC2–AC8 chưa verify, cần SQL Server 🔑)

# N7-3 — Migration tự động cho Booking và Site · Test Report

- **Ngày:** 2026-12-19 · **Vòng:** 1
- **Phạm vi theo yêu cầu người dùng:** chỉ test bằng build + đọc code. Không viết test mới, không chạy `dotnet test`, không kết nối SQL Server.

## 1. Đối chiếu tiêu chí nghiệm thu
| Tiêu chí | Cách kiểm tra | Kết quả |
|---|---|---|
| AC1 | `dotnet build BaseRepo.slnx` = 0 Error; `Booking.Api/bin/Debug/net10.0/Migrations/V001__init_schema.sql` tồn tại (14.9K) | ✅ PASS |
| AC2 | Chưa chạy. Đọc code: V001 có 6 `CREATE TABLE` bọc `IF OBJECT_ID`, không `USE`/`CREATE DATABASE` | chưa verify, cần SQL Server 🔑 |
| AC3 | Chưa chạy. Cần log "0 applied, 1 skipped" ở lần khởi động thứ 2 | chưa verify, cần SQL Server 🔑 |
| AC4 | Chưa chạy. Đọc code: V001 idempotent (22 guard `IF OBJECT_ID`/`sys.indexes` cho 6 bảng + index) nên về lý thuyết không lỗi trên DB đã chạy tay `BaseBooking.sql` | chưa verify, cần SQL Server 🔑 |
| AC5 | Chưa chạy. Đọc code: thư mục `Migrations` thiếu -> `MigrationScriptLoader.cs:20` trả rỗng, runner log "no migrations found" (`DatabaseMigrationRunner.cs:72`) | chưa verify, cần SQL Server 🔑 |
| AC6 | Chưa chạy (Site chạy trước Gateway trên DB trống) | chưa verify, cần SQL Server 🔑 |
| AC7 | Chưa chạy. Đọc code: runner dùng `sp_getapplock`/`sp_releaseapplock` (`DatabaseMigrationRunner.cs:156,186`), nhưng chưa chứng minh được tình huống đồng thời | chưa verify, cần SQL Server 🔑 |
| AC8 | Chưa chạy (cần file probe tạm trong Site) | chưa verify, cần SQL Server 🔑 |

## 2. Kết quả chạy
- Lệnh: `dotnet build BaseRepo.slnx`
- Kết quả: **0 Error · 993 Warning** (warning nullable CS8601, ASP0014, NU1903 có sẵn từ trước). Báo cáo implementation log ghi 958 Warning; chênh lệch do đếm lại trên lần build này.
- Không chạy `dotnet test` (theo yêu cầu). Tổng test: 0 chạy.

## 3. Đối chiếu code (chỉ đọc)
- `Booking.Api/Program.cs`: `using CommonLibs.Migrations;` (dòng 5), `builder.Build()` dòng 67, `await app.RunDatabaseMigrationsAsync();` dòng 69, `app.Run()` dòng 92 -> migration chạy trước `Run()`.
- `Site.Api/Program.cs`: `using` dòng 3, `Build()` dòng 85, `RunDatabaseMigrationsAsync` dòng 87, `app.Run()` dòng 119 -> đúng.
- Site không có file migration nên `bin/.../Migrations` của Site không xuất hiện: đúng dự kiến.
- V001 Booking: 6 bảng + index, guard idempotent, không `USE`/`CREATE DATABASE`.
- Giới hạn: không chạy script nên chưa kiểm chứng cú pháp T-SQL trên server thật (đặc biệt cách tách `GO` của runner).

## 4. Test mới đã thêm
Không có (theo yêu cầu người dùng).

## 5. Lỗi
Không có lỗi build. Rủi ro còn lại: AC2–AC8 phải verify thủ công trên máy có SQL Server trước khi đánh ✅ trong roadmap.
