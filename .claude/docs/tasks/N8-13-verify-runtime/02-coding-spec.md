# N8-13 — Verify runtime toàn bộ N8 🔑 · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Phụ thuộc:** N8-1..N8-12 · **Cần:** 🔑 SQL Server, Redis, RabbitMQ, trình duyệt có 2 subdomain cùng domain gốc

## 1. Phạm vi
Chạy script SQL theo thứ tự, chạy 5 service, thực hiện mọi AC loại "Tay" của N8-1..N8-12, chạy lại bộ test cách ly 2 Site.

## 2. Ngoài phạm vi
- Sửa code (lỗi phát hiện ghi vào task tương ứng).

## 2b. Phân tích ảnh hưởng
Không đổi code.

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `.claude/docs/tasks/N8-13-verify-runtime/04-test-report.md` | Tạo | Kết quả từng AC |

## 4. Thay đổi cơ sở dữ liệu
Chạy các script N8 trên DB dev, không dùng dữ liệu thật.

## 5. API / giao diện
Không có API mới.

## 6. Tên theo convention
Không.

## 7. Luồng xử lý
Script → cấu hình biến môi trường (`INTERNAL_API_KEY`, khoá API) → chạy service → checklist → dọn fixture.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Mọi AC "Tay" có kết quả PASS/FAIL ghi trong report | Tay |
| AC2 | `test_two_site_isolation.sh` không có FAIL | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · `CommonLibs/BaseSQL/multi-tenant/tests/test_two_site_isolation.sh`
