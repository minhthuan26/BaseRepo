# N11-1 — Che dữ liệu nhạy cảm trong log · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R1–R4 (`../N11-analyzer-do-performance/01-requirement.md`) · **Phụ thuộc:** không. Làm trước N8.

## 1. Phạm vi
Che giá trị nhạy cảm trong body và query string ở mọi đường log HTTP; không log body của API mật khẩu/token.

## 2. Ngoài phạm vi
- Che tên, SĐT, email; xoá file log cũ; đổi `LogRequestBody`/`LogResponseBody` trong cấu hình.
- Nội dung message của exception.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Ghi log body/query | Log của cả 4 service (CommonLibs dùng chung) | Có, không đổi response trả client |
| Danh sách từ khoá nhạy cảm | `SqlLoggingHelper` (log tham số SQL) | Dùng chung danh sách, thêm `otp` |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `CommonLibs/Logging/SensitiveDataMasker.cs` | Tạo | Danh sách từ khoá; `MaskBody(body, contentType)`, `MaskQueryString(query)`, `IsBodyLoggingDisabled(path)` |
| `CommonLibs/Logging/SerilogExtension.cs` | Sửa | Che rồi mới `TrimBody`; che query; bỏ body của path nhạy cảm |
| `CommonLibs/Logging/Log4netExtension.cs` | Sửa | Như trên |
| `CommonLibs/Middlewares/GlobalExceptionMiddleware.cs` | Sửa | Như trên cho body và query |
| `CommonLibs/Logging/SqlLoggingHelper.cs` | Sửa | Dùng danh sách từ khoá chung |

## 4. Thay đổi cơ sở dữ liệu
Không.

## 5. API / giao diện
Không đổi.

## 6. Tên theo convention
`SensitiveDataMasker` (static, cùng kiểu `SensitiveHeaderMasker`).

## 7. Luồng xử lý
1. Path kết thúc bằng `/authorization/login`, `/authorization/renew-token`, `/change-password`, `/reset-password`, `/import-users` (không phân biệt hoa thường, kể cả có tiền tố Gateway) → không ghi body request và response.
2. JSON: duyệt đệ quy object/array, tên property **chứa** `password|token|secret|authorization|apikey|connectionstring|otp` → `***` (kể cả giá trị là object/array).
3. `application/x-www-form-urlencoded` và query string: che theo tên tham số, cùng danh sách.
4. JSON không parse được, hoặc content type khác (multipart, text) → ghi `[body not logged]`.
5. Che xong mới cắt độ dài.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | `{"data":{"Password":"a","items":[{"refreshToken":"b"}]}}` ra log không còn `a`, `b` | Unit |
| AC2 | `?access_token=xyz&page=1` ra `access_token=***&page=1` | Unit |
| AC3 | Body JSON dài hơn 5000 ký tự có trường mật khẩu ở cuối: không lộ, không lỗi | Unit |
| AC4 | Body JSON hỏng chứa mật khẩu: chỉ ghi `[body not logged]` | Unit |
| AC5 | Login, đổi mật khẩu, renew: log không có body, kể cả khi request lỗi (qua `GlobalExceptionMiddleware`) | Tay |
| AC6 | Response trả client không đổi | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx` (cần M1; chưa có thì test tay và ghi rõ)
