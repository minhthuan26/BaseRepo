# N7 — Migration database tự động khi service khởi động · Phân tích yêu cầu

- **Người viết:** BA (skill `ba-requirements`) · **Ngày:** 2026-12-05 · **Module:** 5 (CommonLibs / hạ tầng chung), áp dụng cho module 1, 2, 3, 4
- **Trạng thái:** Đã chốt câu hỏi mục 9 (2026-12-05) — chờ người dùng duyệt tổng thể để tách task/coding-spec

## 1. Bối cảnh và mục tiêu
Hiện schema và seed được tạo bằng cách chạy tay từng file `Base*.sql` / `seed_*.sql` (hoặc qua màn hình "SQL" dự kiến của SystemManagement). Không có chỗ nào ghi nhận DB đã áp dụng script nào, nên khi có thay đổi schema mới người triển khai phải tự nhớ và dễ chạy sót hoặc chạy trùng.

Mục tiêu: khi một service khởi động, các script SQL **chưa áp dụng** được tự thực thi theo thứ tự phiên bản, mỗi script chỉ chạy đúng một lần trên mỗi DB. Người dùng chính là người triển khai/dev: deploy bản mới là DB tự cập nhật, không cần thao tác tay.

Thành công là: DB trống chạy service lên là có đủ schema và seed; DB đã có bảng sẵn chạy service lên không lỗi, không mất dữ liệu; thêm file migration mới rồi khởi động lại thì chỉ file đó được chạy.

## 2. Yêu cầu gốc
> ở project Base mình cần dựng 1 cơ chế migration database để các lệnh sql được thực thi khi có update mới

## 3. Hiện trạng (từ khảo sát code)
- Chưa có cơ chế migration nào: không EF migrations, DbUp, FluentMigrator; không có bảng lịch sử.
- File SQL hiện có, đều nằm trong `{Service}.Api/SQL/` và được copy ra output bằng `<Content Include="SQL\**" ...>`:
  - `Base/Gateway/Gateway.Api/SQL/BaseSQL.sql` (DB `BaseRepo`, dùng chung với Site), `seed_admin_account.sql` (idempotent một phần).
  - `Base/AdministrativeUnit/AdministrativeUnit.Api/SQL/BaseAdministrativeUnit.sql`, `seed_administrative_unit.sql` (~34 Province, 3321 Ward; chưa xác nhận idempotent), `README.md`.
  - `SportsBooking/Booking/Booking.Api/SQL/BaseBooking.sql` (đã gồm cả Customer, RecurringGroup, Booking).
  - `Site.Api` không có thư mục SQL.
- Các file schema đều là `CREATE TABLE` trần, có `USE <db>` + `GO`, **không idempotent**, chạy lại sẽ lỗi.
- Kết nối: section `ConnectionInfo` {Host, Database, UserName, Password} trong `appsettings.json`, đọc qua `CommonLibs/Utils/SqlConnectionFactory.cs` (UserName/Password mã hóa bằng `EncryptionUtils`). Cả 4 service Host `localhost,1433`.
- `Program.cs` của cả 4 service: giữa `builder.Build()` và `app.Run()` chưa có bước nào chạm DB.
- `BaseContext` (`CommonLibs/BaseDbContext/BaseDbContext.cs`) có `ExecuteAsync` và 3 overload `ExecuteWithTransactionAsync`.
- Triển khai theo mô hình Windows (IIS/Windows Service), không có Docker.
- Quy ước hiện hành (`convention-sql.md`): mỗi thay đổi schema là script mới; không sửa script đã chạy; script chạy lại an toàn khi có thể.

## 4. Luồng nghiệp vụ
**Luồng chính (service sở hữu DB: Gateway, AdministrativeUnit, Booking)**
1. Service khởi động, sau `Build()` và trước `Run()`, gọi bước migrate.
2. Hệ thống kiểm tra DB đích có tồn tại không; chưa có thì tự `CREATE DATABASE`.
3. Lấy khóa chống chạy đồng thời cho DB đó.
4. Tạo bảng lịch sử nếu chưa có.
5. Đọc danh sách file trong thư mục `Migrations/` của service, sắp theo số phiên bản.
6. Với mỗi file chưa có trong lịch sử, theo thứ tự: tách theo dòng `GO`, chạy trong một transaction, rồi ghi một dòng lịch sử (phiên bản, tên, checksum, thời điểm). Lỗi thì rollback, dừng.
7. Nhả khóa, service tiếp tục `Run()`.

**Site (dùng chung DB `BaseRepo` với Gateway)**: Site chạy đúng luồng chính ở trên, tự migrate bộ file `Migrations/` của riêng Site, **không chờ Gateway**. Gateway và Site cùng một DB nhưng lịch sử tách theo từng service (cột `Service` trong bảng lịch sử), nên V001 của Site và V001 của Gateway không đụng nhau. Việc hai service cùng DB khởi động đồng thời được R6 (khóa) lo.

**Luồng thêm migration mới (dev)**: thêm file `V<số>__<slug>.sql` vào `Migrations/` của service, build, deploy; lần khởi động kế tiếp tự chạy.

## 5. Quy tắc nghiệp vụ
- R1: Chỉ chạy script chưa có trong bảng lịch sử; thứ tự theo số phiên bản tăng dần; mỗi script chạy đúng một lần trên mỗi DB.
- R2: Cách làm: tự viết trong `CommonLibs` bằng Dapper/SqlClient, **không thêm package mới**.
- R3: Kích hoạt: tự chạy lúc service khởi động. Migration lỗi thì **service dừng (fail-fast)**, log nêu rõ file nào, lỗi gì; script đang chạy bị rollback.
- R4: Mỗi file chạy trong một transaction; tách theo dòng `GO` (SQL Server không hiểu `GO`, đây là lệnh của công cụ client).
- R5: Mỗi service tự migrate của riêng nó, kể cả Site (dùng chung DB `BaseRepo` với Gateway). Bảng lịch sử có cột `Service`; khóa chính là (`Service`, `Version`), số phiên bản đánh độc lập theo từng service. Hiện các bảng Site đang dùng nằm trong V001 của Gateway (từ `BaseSQL.sql`); Site có thư mục `Migrations/` riêng (ban đầu rỗng), migration mới của Site viết ở đó. Việc tách bảng Site khỏi V001 của Gateway là ngoài phạm vi.
- R6: Cơ chế phải chống chạy đồng thời: hai instance cùng khởi động không được chạy một script hai lần hoặc đua nhau.
- R7: Tự `CREATE DATABASE` nếu DB chưa tồn tại; thiếu quyền thì báo lỗi rõ ràng và dừng.
- R8: Script V001 của mỗi service **idempotent** (`IF NOT EXISTS` / `IF OBJECT_ID(...) IS NULL`) để chạy an toàn trên DB cũ đã có bảng. Giữ nguyên các file `Base*.sql` hiện có (không sửa, đúng quy tắc "không sửa script đã chạy"); V001 là bản mới có nội dung tương đương nhưng idempotent. Ngoại lệ so với `convention-sql.md` (mỗi service `USE <db>` đầu script): script migration không cần `USE` vì kết nối đã trỏ đúng DB.
- R9: Seed (admin account, 34 Province/3321 Ward) là **script migration thường, tự chạy** như schema, và cũng phải idempotent để không nhân đôi dữ liệu trên DB đã seed tay.
- R10: Quy ước đặt tên file: `V<số 3 chữ số>__<slug-snake>.sql`, ví dụ `V001__init_schema.sql`, `V002__seed_admin_account.sql`. Số không được trùng, không được nhảy ngược. Thư mục: `{Service}.Api/Migrations/`, copy ra output giống cách `SQL\**` đang làm.
- R11: Ghi checksum mỗi file khi áp dụng; nếu file đã áp dụng bị sửa nội dung sau đó thì **báo lỗi và dừng** (bảo vệ quy tắc không sửa script đã chạy).
- R12: Cơ chế dùng chung nằm ở `CommonLibs`, mỗi service chỉ khai báo tên DB + thư mục migrations + một dòng gọi trong `Program.cs`.

## 6. Trường hợp biên và lỗi
| Tình huống | Hành vi mong đợi |
|---|---|
| DB trống hoàn toàn (chưa có DB) | Tự tạo DB, chạy mọi migration, service lên bình thường |
| DB đã có bảng do chạy tay `Base*.sql`, chưa có bảng lịch sử | V001 idempotent chạy không lỗi, không đụng dữ liệu cũ, ghi lịch sử; các V sau chạy tiếp |
| Hai instance cùng khởi động | Một bên giữ khóa chạy, bên kia chờ rồi thấy đã áp dụng xong, bỏ qua |
| Script lỗi giữa chừng | Rollback script đó, không ghi lịch sử, service dừng, log nêu file + lỗi |
| File đã áp dụng bị sửa nội dung | Báo lỗi checksum, service dừng, không chạy gì tiếp |
| Hai file trùng số phiên bản, hoặc tên sai quy ước | Báo lỗi rõ, service dừng (không đoán) |
| Thư mục `Migrations/` rỗng hoặc không có | Không có gì để chạy; vẫn tạo bảng lịch sử, service lên bình thường |
| Tài khoản SQL thiếu quyền DDL / `CREATE DATABASE` | Log nêu rõ thiếu quyền gì, service dừng |
| Site khởi động trước Gateway trên DB trống | Site tự tạo DB + bảng lịch sử, chạy migration của riêng Site (đang rỗng), lên bình thường; bảng Site do Gateway tạo sau, API Site lỗi cho tới khi Gateway chạy (hiện trạng không đổi) |
| SQL Server không kết nối được | Dừng với log rõ ràng, không nuốt lỗi |
| Script chứa lệnh không chạy được trong transaction (vd `CREATE DATABASE`) | Cơ chế tự xử lý việc tạo DB ở bước riêng; script migration thường không được chứa lệnh loại này |

## 7. Dữ liệu và bảo mật
- Script seed admin chứa tài khoản có mật khẩu mặc định; khi tự chạy mọi môi trường thì **mọi DB mới đều có admin mặc định**. Người dùng đã chọn cách này; ghi nhận là rủi ro đã chấp nhận (xem mục 9, câu hỏi 3).
- Log migration chỉ ghi tên file, phiên bản, thời gian, số dòng ảnh hưởng; **không log nội dung script seed, mật khẩu, connection string**. Dùng `SensitiveHeaderMasker`/`SqlLoggingHelper` có sẵn khi liên quan.
- Chuỗi kết nối vẫn lấy qua `SqlConnectionFactory` (mã hóa như cũ); không hardcode, không đọc `appsettings.Production.json`.
- Tài khoản SQL của service cần quyền DDL (và `CREATE DATABASE` nếu dùng R7). Cấp quyền là việc hạ tầng, ngoài phạm vi code.
- Bảng lịch sử chỉ có service ghi; không có API nào mở ra ngoài.

## 8. Phụ thuộc
- Không phụ thuộc task nào trong roadmap để bắt đầu code.
- Liên quan: **M13/M14** (chạy SQL lên DB thật) sẽ được thay thế phần lớn bởi cơ chế này; **M6/N3-2** (màn hình SQL chạy tay trong SystemManagement) song song, không thay thế, ngoài phạm vi.
- **M1** (dựng xUnit) nếu muốn có unit test tự động cho phần tách `GO`/chọn script chưa áp dụng; thêm package xUnit phải được người dùng duyệt.
- 🔑 Verify chạy thật cần máy có SQL Server (máy dev hiện tại chưa có), cùng tài khoản có quyền DDL.

## 9. Câu hỏi còn mở
Đã chốt (2026-12-05):
- [x] 1. Site **không chờ Gateway**; mỗi service tự migrate của riêng nó (đã sửa R5, luồng Site, bảng biên). Hệ quả: bảng lịch sử thêm cột `Service`.
- [x] 2. Bảng lịch sử tên `SchemaMigration` (cột `Service`, `Version`, `Name`, `Checksum`, `AppliedDate`, `ExecutionMs`), không áp dụng quy tắc `AutoId` + audit. Đồng ý.
- [x] 3. Giữ nguyên: seed admin mặc định tự chạy mọi môi trường. Rủi ro đã chấp nhận; không làm "đổi mật khẩu lần đầu" trong N7.
- [x] 4. Không chờ M1: verify tay trên máy có SQL Server (🔑), không có unit test tự động trong N7.
- [x] 5. Đồng ý: coder kiểm tra seed khi viết V002, không idempotent thì viết lại bằng `IF NOT EXISTS`/`MERGE`.

## 10. Ngoài phạm vi (lần này)
- Rollback/down migration (không có script "lùi"; lùi bằng script mới tiến tới).
- Đưa migration thành tính năng trong SystemManagement hoặc màn hình xem lịch sử.
- Mã hóa `ConnectionItem.Password` trong `system.config`.
- Đồng bộ/so sánh schema (đã là N3-9).
- Cấp quyền SQL cho tài khoản service; cấu hình hạ tầng.
- Dọn hoặc xóa các file `Base*.sql` cũ.
- Đổi tên/di chuyển thư mục `SQL/` hiện có.
