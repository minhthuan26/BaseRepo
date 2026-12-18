# Changelog

Mỗi sprint khi đóng sẽ có một version và một git tag `sprint-<số>`. Rollback: quay về tag của version trước.

| Version | Ngày | Sprint | Nội dung |
|---|---|---|---|
| v0.0.0 | 2026-11-15 | — | Khởi tạo bộ workflow + khởi tạo roadmap |

## Nhật ký chi tiết

- 2026-12-18 — N7-1 (migration database tự động: engine `CommonLibs/Migrations` + áp dụng cho Gateway, V001 schema, V002 seed 38 Function): code xong (2 vòng sửa, Antigravity `gemini-4-hydrogen-medium`), build 0 Error, test PASS theo build + đọc code (không viết test theo yêu cầu), review APPROVE; giữ 🟡 vì chưa chạy thật trên SQL Server. Xem `tasks/N7-1-migration-engine-gateway/06-handover.md`. Chưa commit.
- 2026-12-18 — N7-2 (migration tự động cho AdministrativeUnit: V001 schema Province/Ward idempotent, V002 seed 34 Province + 3321 Ward insert-only, nối `RunDatabaseMigrationsAsync` trong `Program.cs`): code xong (1 vòng, Antigravity `gemini-4-hydrogen-medium`), build 0 Error, test PASS theo build + đọc code (không viết test theo yêu cầu), review APPROVE; giữ 🟡 vì chưa chạy thật trên SQL Server. Spec N7-2 và N7-3 được người dùng duyệt cùng ngày. Xem `tasks/N7-2-migration-administrativeunit/06-handover.md`. Chưa commit.
- 2026-12-19 — N7-3 (migration tự động cho Booking và Site: Booking V001 schema 6 bảng idempotent từ `BaseBooking.sql`, nối `RunDatabaseMigrationsAsync` trong `Program.cs` của Booking và Site, Site chưa có file migration): code xong (1 vòng, Antigravity `gemini-4-hydrogen-medium`), build 0 Error, test PASS theo build + đọc code (không viết test theo yêu cầu), review APPROVE; giữ 🟡 vì chưa chạy thật trên SQL Server (ưu tiên verify AC4, AC7). Xem `tasks/N7-3-migration-booking-site/06-handover.md`. Chưa commit.
- 2026-12-19 — N13 (tách cấu hình Kestrel + CORS ra `appsettings.Hosting.json` cho 4 service; origin CORS đọc từ file, 3 service nội bộ siết từ "cho mọi origin" xuống rỗng; `Kestrel` tùy chọn, bị IIS InProcess bỏ qua): build 0 Error, chưa test runtime nên giữ 🟡. Commit `7e53532`.

- 2026-11-15 — Khởi tạo bộ workflow (init-project).
- 2026-11-15 — N1 (ConfigEnv: env tùy chọn, SystemManagement): code xong + test tự động PASS + review APPROVE, nhưng còn chạy tay các AC cần UI/quyền Administrator nên giữ 🟡. Xem `tasks/N1-configenv-env-tuy-chinh/06-handover.md`.
- 2026-11-15 — N1 ✅: người dùng chạy tay checklist ConfigEnv (UI + quyền Administrator) và xác nhận đạt. Code ở commit `73ca84a`.
- 2026-11-15 — N2-1 (ConfigEnv: sửa biến cốt lõi + backup + khôi phục): code xong (2 vòng), test tự động PASS 54/54, review APPROVE, nhưng còn chạy tay các AC cần UI/quyền Administrator nên giữ 🟡. Xem `tasks/N2-1-backup-khoi-phuc-bien-loi/06-handover.md`.
- 2026-11-15 — N2-2 (ConfigEnv: trình sửa từng mục cho Path/PATHEXT/PSModulePath): code xong (1 vòng), test tự động PASS 37/37, review APPROVE, nhưng còn chạy tay các AC cần UI/quyền Administrator nên giữ 🟡. Xem `tasks/N2-2-trinh-sua-danh-sach/06-handover.md`.
- 2026-11-16 — N2-1, N2-2 ✅ (cha N2 ✅): người dùng chạy tay checklist ConfigEnv (sửa/khôi phục biến cốt lõi, trình sửa danh sách) và xác nhận đạt. Code ở commit `c73bdbb`, `052d90a`.
- 2026-11-16 — N5 ✅ (ConfigEnv: chuyển 4 form sang Designer, tách `FrmCustomEnvEditor` ra file riêng): code xong (1 vòng), test tự động PASS (harness so sánh cây control cũ/mới), review APPROVE, người dùng chạy tay đạt (kể cả DPI cao). Xem `tasks/N5-configenv-chuyen-form-sang-designer/06-handover.md`. Code ở commit `bc960f9`.
- 2026-11-16 — N6 (ConfigEnv: loader + chạy nền cho Lưu/Xóa/Khôi phục, sửa lỗi "trông như đơ"): code xong (1 vòng), test tự động PASS (harness 52/52), review APPROVE, nhưng còn chạy tay (loader, UI không đứng, bấm lặp) nên giữ 🟡. Xem `tasks/N6-configenv-loader-chay-nen/06-handover.md`. Code ở commit `8d9116e` (kèm `Frm_Base`), refactor tất cả form kế thừa `Frm_Base` + mô tả `FrmMain` ở `6e63d53`.
- 2026-11-16 — N4 (ConfigEnv hai lưới System/User, backup mọi thao tác): yêu cầu chốt, tách N4-1/N4-2, spec đã duyệt, chưa code. Docs ở commit `d4268cf`.
- 2026-11-16 — N4-1 (ConfigEnv: dịch vụ biến môi trường theo scope User/Machine + backup mọi thao tác, `Backups/` vào `.gitignore`): code xong (2 vòng: vòng 2 sửa `ListBackups(string)`/`RestoreCoreValue` không kiểm `Scope`), test tự động PASS 46/46, review APPROVE; giữ 🟡 vì nhánh Machine elevated chưa kiểm chứng (phiên test không có quyền Administrator). Xem `tasks/N4-1-dich-vu-env-theo-scope/06-handover.md`. Chưa commit.
- 2026-11-16 — N4-2 (ConfigEnv: giao diện hai lưới System/User, thao tác theo lưới đang chọn, picker khôi phục theo scope): code xong (1 vòng), test tự động PASS (harness 29/29), review APPROVE (5 minor), nhưng còn chạy tay checklist AC4–AC9 (Administrator) nên giữ 🟡. Xem `tasks/N4-2-giao-dien-hai-luoi-system-user/06-handover.md`. Chưa commit.
- 2026-11-16 — N4-1, N4-2, N4 ✅ và N6 ✅: người dùng chạy tay checklist ConfigEnv (loader/UI không đứng, hai lưới System/User, thêm/sửa/xóa/khôi phục theo scope, backup) và xác nhận đạt. Code ở commit `8d9116e`, `b70457a`, `27c7c19`.
- 2026-11-15 — Khởi tạo roadmap (roadmap-init): 7 module, việc tồn đọng M1–M21 rút từ code + Progress Log `claude.md`; mã N kế tiếp: N1.
- 2026-12-13 — Thêm N8 (nền tảng Login / Portal module / Thông báo realtime) vào roadmap; yêu cầu đang nháp, chờ chốt.
- 2026-12-13 — N8: chốt yêu cầu, tách 13 task và viết spec (chờ duyệt); đề xuất N9, N10; ghi hướng web đăng ký hiến máu công khai vào M21.
- 2026-12-13 — N8: người dùng duyệt 13 spec (N8-1..N8-13); chưa code.
- 2026-12-13 — N11: thêm Analyzer (đo performance API), nháp yêu cầu; N12: đề xuất xử lý queue heartbeat không có consumer.
- 2026-12-13 — N11: chốt yêu cầu, tách 8 task và viết spec (chờ duyệt).
- 2026-12-13 — N11: người dùng duyệt 8 spec (N11-1..N11-8); chưa code.
- 2026-12-13 — N11-1 (che dữ liệu nhạy cảm trong log): bản đầu tiên (commit `4639569`, nhánh `feature/N11-1-che-du-lieu-nhay-cam-trong-log`): code xong (1 vòng sửa sau review), build 0 Error, review APPROVE; bỏ bước Test. Đề xuất log YARP ban đầu ghi mã N13, nay đổi thành N14. Đã được gộp vào bản 2026-12-19 bên dưới.
- 2026-12-19 — N11-1 (gộp bản 2026-12-13 với bản làm lại cùng ngày): `SensitiveDataMasker` che body/query ở Serilog, Log4net, `GlobalExceptionMiddleware`, không ghi body các API mật khẩu/token; thêm try/catch riêng cho việc đọc body (lỗi log không còn làm request 500); kèm `BuildDeclareStatements` xuống dòng sau mỗi `DECLARE` và log SQL ghi tên database. Người dùng tự build và test, review APPROVE vòng 2; N11 giữ 🟡 vì còn N11-2..N11-8. Xem `tasks/N11-1-che-du-lieu-nhay-cam-trong-log/06-handover.md`.
