# N11-1 — Che dữ liệu nhạy cảm trong log · Code Review

- **Reviewer:** Claude (tự review, chế độ B) · **Ngày:** 2026-12-13 · **Vòng:** 2 (kết quả hiện hành ở mục "Vòng 2")
- **Phạm vi:** diff chưa commit so với `aca70bf` của 5 file trong `CommonLibs` (gồm file mới `SensitiveDataMasker.cs`). Bỏ qua `CommonLibs/BaseRabbitMQ/db` và `*.stackdump`.
- **Test:** **chưa có test.** Bước Test được bỏ theo yêu cầu người dùng; không viết, không chạy test ở cả hai vòng. AC1–AC6 chưa được kiểm chứng khi chạy.

## Vòng 2

Build do Claude (điều phối) chạy lại: 0 Error. Reviewer không build lại.

### Kết quả kiểm tra hai phát hiện vòng 1
| Phát hiện | Trạng thái | Kiểm chứng (đọc code) |
|---|---|---|
| blocker: JSON trùng key làm request lỗi 500 | Đã sửa | `SensitiveDataMasker.cs:106-120`: `MaskJson` bắt `Exception`, bao cả parse, duyệt (dòng 127) và `ToJsonString`, trả `[body not logged]`. Request đi tiếp tới `next()`. |
| minor: `responseBody` giữ nội dung thô khi che lỗi | Đã sửa | `SerilogExtension.cs:159-166`, `Log4netExtension.cs:148-155`: nội dung thô nằm ở biến `rawResponseBody`, `responseBody` chỉ được gán kết quả đã che và cắt. |

### Lỗi mới do việc sửa
Không có phát hiện blocker, major hay minor mới. Body JSON trùng key nay không được ghi nội dung (đúng R3), response trả client không bị đụng tới.

## Đánh giá theo tiêu chí (sau vòng 2)
- **Đúng spec:** đủ các mục 7.1–7.5 về mặt code; chỉ sửa đúng 5 file được phép. AC1–AC4 và AC6 đúng khi đọc code; AC5 cần chạy tay.
- **Đúng convention:** tên và vị trí file đúng (`SensitiveDataMasker` cạnh `SensitiveHeaderMasker`); dùng chung một danh sách từ khoá.
- **Hiệu quả:** thêm một lần parse và serialize cho mỗi body JSON được log; chấp nhận được. Không đụng DB.
- **An toàn:** body của login, renew token, đổi mật khẩu, import user không được ghi; query string được che ở cả 3 đường log; `SqlLoggingHelper` thêm `otp`. File export user đã kiểm tra `UserExportMap`: không có mật khẩu hay token.
- **Dễ bảo trì và đủ test:** không có code chết hay `TODO`. **Không có test nào** (bỏ theo yêu cầu người dùng nên không tính là phát hiện chặn).

## Phạm vi ảnh hưởng
Kiểm tra bằng Grep ở vòng 1 (spec mục 2b không dùng CodeGraph); vòng 2 không đổi chữ ký hàm nào.
- `UseDynamicLogging` và `GlobalExceptionMiddleware`: `Program.cs` của Gateway, Site, AdministrativeUnit, Booking.
- `SqlLoggingHelper`: chỉ `BaseDbContext.cs:223-224`.
- Thay đổi quan sát được trong log: `QueryString` không còn `?` đầu; content type không phải JSON/form ghi `[body not logged]`; `GlobalExceptionMiddleware` nay cắt body ở 5000 ký tự.

## Đề xuất sau (minor, không chặn)
- `SensitiveDataMasker.cs:117`: thêm comment nói vì sao bắt `Exception` (che log không được làm hỏng request), để sau này không bị thu hẹp lại.
- Thêm unit test cho `SensitiveDataMasker` (gồm ca JSON trùng key) khi dự án có test project.
- `GlobalExceptionMiddleware.cs:73-76` cố định 5000 ký tự, không đọc `LoggingOptions.MaxBodyLength` (cả 4 service hiện cũng cấu hình 5000).
- Ngoài phạm vi task, chưa kiểm chứng bằng log thật: `appsettings.Serilog.json` chỉ hạ mức `Microsoft`, không hạ `Yarp`; YARP thường ghi URL đích kèm query string ở mức Information, không đi qua `MaskQueryString`. Nên xử lý trước khi N8 (socket) truyền `access_token` trên query.

## Lịch sử: Vòng 1 (kết quả REQUEST_CHANGES)
| Mức độ | File:dòng | Vấn đề | Gợi ý sửa |
|---|---|---|---|
| blocker | `CommonLibs/Logging/SensitiveDataMasker.cs:106-120`; gọi tại `SerilogExtension.cs:124`, `Log4netExtension.cs:114` | `JsonNode.Parse` chấp nhận JSON trùng key, `JsonObject` ném `ArgumentException` khi duyệt, lọt khỏi `catch (JsonException)`. Request body được che trước `next()`, nên request không tới handler; middleware log nằm ngoài `GlobalExceptionMiddleware` nên client nhận 500 không theo `Response<T>`. Ảnh hưởng cả 4 service, không cần đăng nhập. Trái AC6. Kết luận từ đọc code, chưa chạy thử. | Bắt `Exception` trong `MaskJson`, trả `BodyNotLogged`. |
| minor | `SerilogExtension.cs:161-171`, `Log4netExtension.cs:150-160` | `responseBody` được gán nội dung thô rồi mới che; nếu che ném lỗi, body chưa che, chưa cắt vẫn được ghi log (trái R3). | Đọc vào biến tạm, chỉ gán `responseBody` bằng kết quả đã che và cắt. |

VERDICT: APPROVE
