# N11-1 — Che dữ liệu nhạy cảm trong log · Code Review

- **Reviewer:** Claude (tự review, chế độ B) · **Ngày:** 2026-12-19 · **Vòng:** 1
- Không chạy build/test (người dùng tự chạy). Đánh giá dựa trên đọc code; không thấy lỗi biên dịch.

## 1. Phát hiện
| Mức độ | File:dòng | Vấn đề | Gợi ý sửa |
|---|---|---|---|
| major | `CommonLibs/Logging/SensitiveDataMasker.cs:142-160` (gọi từ `SerilogExtension.cs:124`, `Log4netExtension.cs:114`) | `MaskJsonBody` chỉ bắt `JsonException`. `JsonNode.Parse`/`ToJsonString` có thể ném loại khác với body do client điều khiển (ví dụ chuỗi escape surrogate lẻ `"\ud800"` khi ghi lại, key trùng tùy phiên bản runtime). Ở Serilog và Log4net, `MaskBody` nằm trong `try` ngoài cùng của middleware: exception đi vào nhánh `Fatal Error` rồi `throw;` nên request bị 500 chỉ vì log. Trước thay đổi, bước log không bao giờ làm hỏng request. Đây là regression trên cả 4 service. Rủi ro chưa kiểm chứng bằng chạy thật. | Đổi thành `catch (Exception)` → trả `BodyNotLogged` (fail-closed). Cân nhắc bọc luôn khối đọc/che request body ở Serilog/Log4net bằng try/catch riêng như khối response (ghi `SelfLog`/`_logger.Warn`, không rethrow). Thêm unit test: `{"a":"\ud800"}`, body lồng sâu hơn 64 cấp, key trùng. |
| minor | `GlobalExceptionMiddleware.cs:79` | `TrimBody(requestBody)` dùng mặc định 5000, không theo `options.MaxBodyLength`. Trước đây body không bị cắt. Hợp spec (che rồi mới cắt), chỉ là đổi hành vi. | Ghi nhận. Nếu cần cùng cấu hình thì truyền `MaxBodyLength` qua cách khác (ngoài phạm vi). |
| minor | `BaseDbContext.cs:225-253` (ngoài phạm vi N11-1) | Biên dịch đúng: `Connection` là `IDbConnection` (dòng 147), `Database` có sẵn, `databaseName` nằm ngoài `try` nên dùng được trong `catch`. Nhưng log `failed` không còn `{SqlParameters} {SqlCommand}`, nên mất thông tin debug khi SQL lỗi. | Ghi nhận cho task riêng. Nếu cố ý bỏ thì ghi vào log của task đó. Không tính lỗi N11-1. |
| minor | `SensitiveDataMasker.cs:48` | Khớp theo `Contains` nên key như `footprint`, `hotpoint` (chứa `otp`) bị che thừa. Đúng spec ("chứa"), chỉ che dư, không lộ dữ liệu. | Chấp nhận. |
| minor | cả 5 file / test | Chưa có test project (`*Tests*.csproj` không tồn tại), AC1–AC4 chưa có unit test. | Làm test tay hoặc thêm test khi có M1. Ghi rõ trong `04-test-report.md`. |

## 2. Đối chiếu AC và các điểm được yêu cầu kiểm tra
- **AC1** (đạt): `MaskJsonNode` duyệt đệ quy object/array. `Password` và `items[].refreshToken` ra `***`. Giá trị là object/array cũng bị thay cả nhánh bằng `***` (`obj[key] = MaskedValue`, dòng 169-172). `obj.ToList()` là snapshot nên sửa node khi duyệt là an toàn. Gán `string` → `JsonNode?` hợp lệ.
- **AC2** (đạt): `MaskQueryString` giữ `?`, che theo tên đã `UrlDecode`, giữ nguyên key gốc. `?access_token=xyz&page=1` → `?access_token=***&page=1`. Chi tiết nhỏ: `RemoveEmptyEntries` làm mất `&&` thừa, không ảnh hưởng.
- **AC3** (đạt): thứ tự `MaskBody` rồi `TrimBody` ở cả Serilog, Log4net, GlobalExceptionMiddleware. Trường mật khẩu ở cuối body dài vẫn bị che. Trường hợp lỗi: xem phát hiện major.
- **AC4** (đạt với JSON hỏng thông thường): `JsonException` → `[body not logged]`, không lộ nội dung. Content type khác JSON/form (multipart, xml, text) → `[body not logged]`. Content type rỗng → `[body not logged]`.
- **Path nhạy cảm** (đạt): `IsBodyLoggingDisabled` dùng `EndsWith` không phân biệt hoa thường, bỏ `/` cuối, nên tiền tố Gateway vẫn khớp. Cả 3 đường đều chặn trước khi đọc: Serilog (`:113`, `:152`), Log4net (`:103`, `:141`), GlobalExceptionMiddleware (`:47`). Query string vẫn log nhưng đã che. Nhánh `context.Items["RequestBody"]` không ai gán (theo log triển khai), nằm trong khối đã chặn nên không rò rỉ.
- **Response trả client không đổi** (đạt): `Seek(0)` trước và sau khi đọc, `CopyToAsync` ở `:205-206` (Serilog) và `:223-224` (Log4net) vẫn `Seek(0)` rồi copy. Request body: `Position = 0` sau khi đọc. Không đọc stream hai lần sai. Nhánh `BodyNotLogged` không đụng stream.
- **GlobalExceptionMiddleware** (đạt): chỉ đọc khi `Body.CanSeek`, nên body không seekable cho kết quả rỗng, không ném lỗi. Mọi thứ nằm trong `try/catch` nên không làm hỏng việc trả lỗi cho client.
- **Sót đường log** (đạt): grep `QueryString|RequestBody|ResponseBody|ReadToEnd|EnableBuffering` trong `CommonLibs/**/*.cs` chỉ còn 3 file đã sửa. Không còn chỗ ghi body/query thô. Hai hàm `TrimBody`/`IsLoggableContentType` cục bộ đã xóa, không còn nơi gọi.
- **Phạm vi file** (đạt): chỉ 5 file được phép. `BaseDbContext.cs` là việc ngoài task, đã ghi nhận.
- **Thay đổi hành vi có chủ đích**: body `application/xml` và `text/plain` giờ ghi `[body not logged]` (theo spec mục 7 bước 4).
- **Convention backend**: tên `SensitiveDataMasker` static cùng kiểu `SensitiveHeaderMasker`; comment giải thích vì sao; không thêm dependency. `SqlLoggingHelper` dùng chung danh sách, thêm `otp` đúng spec.

## 2b. Phạm vi ảnh hưởng
Không dùng CodeGraph. Đã grep tay: `SensitiveDataMasker` chỉ được gọi từ 3 file log và `SqlLoggingHelper`; hàm cục bộ đã xóa không còn tham chiếu. Chữ ký công khai cũ không bị đổi.

## 3. Đề xuất sau (minor, không chặn)
- Thêm test project (M1) với unit test cho AC1–AC4 và các ca biên: surrogate lẻ, JSON lồng sâu, key trùng, form-urlencoded, `null`.
- Cân nhắc thêm `/change-password` và các path đổi mật khẩu khác nếu có route khác tên.
- Việc `BaseDbContext` bỏ SQL/tham số khỏi log `failed` nên xác nhận riêng.

---

## Vòng 2 (sau vòng sửa 1) · 2026-12-19
Không chạy build/test (người dùng tự chạy). Kết quả dựa trên đọc code. Vòng 1 kết luận REQUEST_CHANGES vì 1 major; nội dung vòng 1 giữ nguyên ở trên.

### Đối chiếu phát hiện major vòng 1: ĐÃ XỬ LÝ ĐÚNG
- `SensitiveDataMasker.cs:142-162`: `MaskJsonBody` giờ `catch (Exception)` trả `BodyNotLogged` (fail-closed), có comment giải thích. Không lộ nội dung khi lỗi.
- `SerilogExtension.cs:113-149` và `Log4netExtension.cs:103-139`: khối đọc/che request body có `try/catch (Exception)` riêng, đặt trước `await next()`. Lỗi chỉ gán `requestBody = BodyNotLogged` và ghi `SelfLog.WriteLine` (Serilog) / `_logger.Warn` (Log4net), không rethrow. Lỗi khi log không còn làm request 500 và không rơi vào nhánh `Fatal Error`.
- Reset stream: `EnableBuffering()` + `Position = 0`, đọc trong `try`, `finally` đặt `Position = 0` nếu `CanSeek`. Reset chạy cả khi `ReadToEndAsync` ném lỗi. `MaskBody`/`TrimBody` chạy sau `finally`, nên lỗi ở bước che không ảnh hưởng vị trí stream. Nhánh content type không phải JSON/form hoặc path bị chặn không đụng stream.
- Biên dịch: `requestBody` khai báo ngoài `try` (Serilog `:94`, Log4net `:87`), phạm vi hợp lệ cho cả block lẫn phần log phía sau. `using Serilog.Debugging` có sẵn (`SerilogExtension.cs:11`) nên `SelfLog` hợp lệ. `_logger.Warn(string)` đúng API `log4net.ILog`. `catch (Exception ex)` dùng `ex.Message` ở cả hai chỗ. Không thấy lỗi biên dịch, không thấy biến trùng tên với khối response (`ex` nằm ở phạm vi catch riêng).
- Không nuốt lỗi sai chỗ: catch mới chỉ bọc bước đọc/che body phục vụ log. Lỗi thật của request vẫn đi qua `next()` và catch ngoài cùng như cũ. Nếu đọc body lỗi do client (ví dụ ngắt kết nối), lỗi đó sẽ tái hiện khi pipeline phía sau đọc body, nên không che giấu lỗi nghiệp vụ.

### Phát hiện mới
Không có blocker hay major mới. Một ghi nhận minor nhỏ: nếu chính lệnh `Position = 0` trong `finally` ném lỗi (stream đã hỏng) thì catch ngoài sẽ bắt và ghi `BodyNotLogged`; stream hỏng như vậy vốn không dùng lại được, không đổi đánh giá.

### Các minor vòng 1
Vẫn chỉ là ghi nhận, không đổi: `TrimBody` mặc định 5000 ở `GlobalExceptionMiddleware`, log `failed` của `BaseDbContext` (ngoài phạm vi), `otp` che thừa theo `Contains`, chưa có test project. Mục "Đề xuất sau" ở trên còn nguyên. Ca test nên thêm khi có M1: `{"a":"\ud800"}`, JSON lồng sâu, key trùng, body request lỗi giữa chừng.

VERDICT: APPROVE
