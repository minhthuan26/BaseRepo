# N7-2 — Migration tự động cho AdministrativeUnit · Implementation Log

- **Người thực hiện:** Antigravity (yêu cầu model `gemini-4-hydrogen-medium`, qua MCP `use_antigravity`), Claude kiểm tra diff + build · **Ngày:** 2026-12-18 · **Vòng:** 1
- **Commit gốc:** `5af5b68178f796650bd99041782c7e84dc0eec98` (cây làm việc chỉ có 2 thay đổi do Claude sửa dòng "✅ đã duyệt" ở spec N7-2 và N7-3 theo lệnh "duyệt toàn bộ N7")

## 1. File đã tạo/sửa
| Đường dẫn | Tạo/Sửa | Tóm tắt |
|---|---|---|
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Program.cs` | Sửa | `using CommonLibs.Migrations;` + `await app.RunDatabaseMigrationsAsync();` ngay sau `builder.Build()` |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/AdministrativeUnit.Api.csproj` | Sửa | `<Content Include="Migrations\**" CopyToOutputDirectory="PreserveNewest" />` cạnh `SQL\**` |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Migrations/V001__init_schema.sql` | Tạo | Từ `SQL/BaseAdministrativeUnit.sql`, bỏ `USE`, `CREATE TABLE` bọc `IF OBJECT_ID(...) IS NULL`, index bọc `sys.indexes` |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Migrations/V002__seed_administrative_unit.sql` | Tạo | Seed tự chứa: biến bảng `@SeedProvinces` (34 dòng) và `@SeedWards` (3321 dòng, 7 câu INSERT mỗi câu ≤500 dòng), rồi `INSERT ... WHERE NOT EXISTS` theo `Code` |
| `.claude/docs/tasks/N7-2-.../02-coding-spec.md`, `N7-3-.../02-coding-spec.md` | Sửa (Claude) | Đổi trạng thái duyệt thành ✅ (2026-12-18) |

## 2. Quyết định kỹ thuật
- V002 không dùng bảng staging/`#temp`/`BULK INSERT` như seed gốc. Dữ liệu được nhúng sẵn vào biến bảng, cột `Type` lấy sẵn từ `administrative_units.short_name` (Thành phố/Tỉnh/Phường/Xã/Đặc khu), nên không cần join lúc chạy.
- Seed theo kiểu insert-only theo `Code`: hàng đã có (kể cả bị sửa tay) giữ nguyên. Khác seed gốc ở chỗ gốc bỏ qua cả bảng nếu bảng đã có dữ liệu bất kỳ; bản mới bổ sung được hàng thiếu.
- V002 có đúng 2 dòng `GO`: sau INSERT Province và sau INSERT Ward. Biến bảng `@SeedWards` khai báo và dùng trong cùng một batch, nên không bị mất phạm vi qua `GO` (engine tách batch theo dòng `GO`, `SqlBatchSplitter`).
- Không đụng engine `CommonLibs`, `SQL/*`, `appsettings.json`.

## 3. Điểm lệch so với spec
Không có. Ghi nhận: MCP cảnh báo "Model 'gemini-4-hydrogen-medium' was not found in `agy models` output" dù `antigravity_models` có liệt kê model này; chưa rõ agy đã dùng đúng model hay model mặc định. Kết quả không bị ảnh hưởng vì đã kiểm chứng độc lập (mục 4).

## 4. Kết quả build và kiểm chứng (Claude làm lại, không dựa lời tự báo cáo)
- `dotnet build BaseRepo.slnx`: ✅ 0 Error (chạy 2 lần: trước khi giao và sau khi code).
- `bin/Debug/net10.0/Migrations/` của AdministrativeUnit.Api có `V001__init_schema.sql` (3.7K), `V002__seed_administrative_unit.sql` (238.7K) → AC1 đạt.
- `git diff`: chỉ 2 file sửa đúng danh sách (+4 dòng), thư mục `Migrations/` mới; không file nào ngoài danh sách.
- Đối chiếu dữ liệu bằng script: 3321/3321 Ward trong V002 trùng seed gốc ở cả `Code`, `Name`, `Type`, `NameWithType`, `ProvinceCode`, `Slug`; 0 `Code` trùng; 34 Province.
- Chưa chạy thật trên SQL Server → AC2–AC7 chưa verify (🔑).

## 5. Việc cần chú ý cho Tester / Reviewer
- Người dùng yêu cầu chỉ test bằng build: Tester chỉ xác nhận AC1 và đọc code; AC2–AC7 ghi là chưa verify.
- Reviewer xem kỹ: tính idempotent V001/V002; `Type` của Province trong `@SeedProvinces` khớp seed gốc; câu `CREATE TABLE` không có `GO` sau `IF OBJECT_ID` (đúng, `IF` áp dụng cho câu kế tiếp trong cùng batch).
- Cột `CreatedDate` được set `SYSDATETIME()` như seed gốc.
