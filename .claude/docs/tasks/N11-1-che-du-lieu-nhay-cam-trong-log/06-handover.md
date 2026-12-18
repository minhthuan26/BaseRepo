# N11-1 — Che dữ liệu nhạy cảm trong log · Bàn giao

- **Ngày:** 2026-12-13 · **Trạng thái:** 🟡 đã code và review, **chưa test** · **Sprint:** — (chạy lẻ bằng `/task-run`)

## 1. Tóm tắt
Log HTTP của cả 4 service (dùng chung `CommonLibs`) giờ che giá trị nhạy cảm trong body và query string trước khi ghi. Body của đăng nhập, gia hạn token, đổi/đặt lại mật khẩu và import user không được ghi. Tên bị coi là nhạy cảm: tên **chứa** `password`, `token`, `secret`, `authorization`, `apikey`, `connectionstring`, `otp` (không phân biệt hoa thường). Theo đọc code, response trả client không đổi; chưa kiểm chứng khi chạy.

## 2. Giải thích luồng xử lý
```
Request → middleware log (UseDynamicLogging: Serilog hoặc Log4net)
        → GlobalExceptionMiddleware → Controller
        ← middleware log ghi response
```
1. `SensitiveDataMasker.IsBodyLoggingDisabled(path)`: path kết thúc bằng `/authorization/login`, `/authorization/renew-token`, `/change-password`, `/reset-password`, `/import-users` thì không đọc, không ghi body hai chiều.
2. Request body: nếu content type thuộc loại được log thì đọc, `MaskBody`, rồi mới `TrimBody`; loại khác (multipart…) ghi `[body not logged]`.
3. `MaskBody`: JSON được duyệt đệ quy, property nhạy cảm thành `***`; form-urlencoded che theo tên tham số; JSON lỗi (kể cả trùng key) hoặc content type khác trả `[body not logged]`.
4. Response body: đọc vào biến tạm, chỉ gán kết quả đã che và cắt.
5. `QueryString` đi qua `MaskQueryString` (kết quả không còn dấu `?` đầu).
6. Khi có exception, `GlobalExceptionMiddleware` áp cùng quy tắc cho body và query.
7. Log tham số SQL (`SqlLoggingHelper`) dùng chung danh sách từ khoá.

Không có truy vấn DB, không đổi kiểm tra quyền.

## 3. File đã thay đổi
| Đường dẫn | Vai trò |
|---|---|
| `CommonLibs/Logging/SensitiveDataMasker.cs` (mới) | Danh sách từ khoá và các hàm che |
| `CommonLibs/Logging/SerilogExtension.cs` | Áp dụng cho log Serilog |
| `CommonLibs/Logging/Log4netExtension.cs` | Áp dụng cho log log4net |
| `CommonLibs/Middlewares/GlobalExceptionMiddleware.cs` | Áp dụng cho log lỗi |
| `CommonLibs/Logging/SqlLoggingHelper.cs` | Dùng danh sách chung |

## 4. Thay đổi DB
Không.

## 5. Cách chạy và kiểm tra
- Build: `dotnet build BaseRepo.slnx` → 0 Error.
- Kiểm tra tay (chưa làm), xem file trong `Logs/` sau mỗi bước:
  1. Login, đổi mật khẩu, renew token, kể cả trường hợp lỗi: log không có body.
  2. Gọi API kèm `?access_token=xyz&page=1`: log ghi `access_token=***&page=1`.
  3. POST JSON có `password` lồng trong object/array: log ghi `***`.
  4. POST JSON trùng key hoặc hỏng: request không lỗi 500 do logging, log ghi `[body not logged]`.
  5. So response client nhận được với trước khi đổi.

## 6. Kết quả kiểm chứng
- Test: bỏ qua theo yêu cầu (xem `04-test-report.md`).
- Review: vòng 1 REQUEST_CHANGES (1 blocker, 1 minor), vòng 2 APPROVE, chỉ đọc code (xem `05-review.md`).
- Đường lùi: revert commit của task.

## 7. Rủi ro và lưu ý
- AC1–AC6 chưa kiểm chứng khi chạy.
- `GlobalExceptionMiddleware` cắt body ở 5000 ký tự cố định, không đọc `LoggingOptions.MaxBodyLength`.
- Body `text/plain`, XML và multipart không còn được ghi.
- File log cũ vẫn có thể chứa mật khẩu/token dạng thường (ngoài phạm vi spec).
- Message của exception không được che (ngoài phạm vi spec).

## 8. Việc tồn đọng / đề xuất tiếp theo
- Chạy kiểm tra tay mục 5 hoặc viết unit test AC1–AC4 (cần M1) trước khi đánh ✅.
- N13 (đề xuất, chưa kiểm chứng): Gateway có thể ghi URL đích của YARP kèm query string chưa che; nên xử lý trước khi N8 truyền `access_token` trên query.
- Đề xuất nhỏ: comment vì sao `MaskJson` bắt `Exception`.

## 9. Liên kết
- Yêu cầu: `../N11-analyzer-do-performance/01-requirement.md` · Spec: `02-coding-spec.md`
