# N11-8 — 🔑 Verify runtime Analyzer · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** toàn bộ N11 · **Phụ thuộc:** N11-1 đến N11-7
- **🔑 Cần:** SQL Server, Redis, RabbitMQ, Elasticsearch + Filebeat, chứng chỉ TLS; dữ liệu giả.

## 1. Phạm vi
Chạy thật toàn bộ luồng, chạy các tiêu chí "Tay" của N11-1..N11-7, ghi kết quả. Không thêm tính năng.

## 2. Ngoài phạm vi
- Test tải; sửa lỗi lớn (mở task riêng).

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
Không đổi code.

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `.claude/docs/tasks/N11-8-verify-runtime/{04-test-report.md,06-handover.md}` | Tạo | Kết quả |
| `.claude/docs/{roadmap.md,changelog.md}` | Sửa | Trạng thái |

## 4. Thay đổi cơ sở dữ liệu
Chạy `BaseAnalyzer.sql` trên DB dev.

## 5. API / giao diện
Không.

## 6. Tên theo convention
Không.

## 7. Luồng xử lý
Cài theo `Base/Analyzer/deploy/README.md` → gọi API qua Gateway → kiểm tra Elasticsearch, 4 báo cáo, ghi SQL, báo cáo dài hạn, tìm mật khẩu/token trong file log và index.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Request gọi ra xuất hiện trong báo cáo trong 1 phút, đúng service, API, Site | Tay |
| AC2 | Tìm mật khẩu test và access token trong toàn bộ file log và index: không có | Tay |
| AC3 | Mọi tiêu chí "Tay" của N11-1..N11-7 đạt | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
