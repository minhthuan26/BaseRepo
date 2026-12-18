# N11-1 — Che dữ liệu nhạy cảm trong log · Bàn giao

- **Ngày:** 2026-12-19 · **Trạng thái:** ✅ xong (task con của N11, N11 vẫn 🟡) · **Sprint:** —

## 1. Tóm tắt
Mọi đường log HTTP của 4 service giờ che giá trị nhạy cảm trong body và query string, và không ghi body của các API mật khẩu/token. Danh sách từ khoá nhạy cảm (`password`, `token`, `secret`, `authorization`, `apikey`, `connectionstring`, `otp`) nằm ở một chỗ (`SensitiveDataMasker`) và được log SQL dùng chung. Response trả client không đổi. Lỗi ở bước che/log không còn làm request trả 500.

## 2. Giải thích luồng xử lý
Thuật ngữ: **mask** = thay giá trị bằng `***`; **body không ghi** = log chỉ có `[body not logged]` hoặc rỗng.

```
Request → Serilog/Log4net middleware (CommonLibs/Logging)
   │  path nhạy cảm?  ── có ──► không đọc request/response body
   │       │ không
   │  Content-Type JSON/form? ── không ──► "[body not logged]"
   │       │ có
   │  đọc body → MaskBody (JSON đệ quy / form) → TrimBody (cắt sau khi che) → log
   │  QueryString → MaskQueryString → log
   ▼
 next() → Controller (không bị đổi)
   ▼ (nếu có exception)
 GlobalExceptionMiddleware: cùng quy tắc cho RequestBody + QueryString trong log lỗi
 SQL: SqlLoggingHelper.GetSafeParameters → IsSensitiveKey → "***"
```

Chi tiết theo code:
1. **Path nhạy cảm** — `SensitiveDataMasker.IsBodyLoggingDisabled` (`SensitiveDataMasker.cs:57`): path kết thúc bằng `/authorization/login`, `/authorization/renew-token`, `/change-password`, `/reset-password`, `/import-users`, không phân biệt hoa thường, nên tiền tố Gateway vẫn khớp. Được gọi ở `SerilogExtension.cs:96`, `Log4netExtension.cs:89`, `GlobalExceptionMiddleware.cs:47`. Khi true thì không đọc body request lẫn response.
2. **Chọn nội dung** — `IsJsonOrFormContentType`; ngoài JSON/form-urlencoded (multipart, xml, text) ghi `[body not logged]` (`SerilogExtension.cs:140`, `Log4netExtension.cs:130`).
3. **Che body** — `MaskBody` (`SensitiveDataMasker.cs:87`): JSON qua `MaskJsonBody` (`:142`) và `MaskJsonNode` (`:164`) duyệt đệ quy object/array, property có tên **chứa** từ khoá thì cả giá trị (kể cả object/array) thành `***`; form-urlencoded che theo tên tham số. JSON hỏng hoặc bất kỳ exception nào → `[body not logged]` (fail-closed).
4. **Cắt độ dài sau khi che** — `TrimBody` (`:112`), nên trường mật khẩu ở cuối body dài vẫn bị che.
5. **Query string** — `MaskQueryString` (`:69`), giữ `?`, che theo tên đã decode: `?access_token=xyz&page=1` → `?access_token=***&page=1`. Gọi ở `SerilogExtension.cs:204`, `Log4netExtension.cs:208`, `GlobalExceptionMiddleware.cs:106`.
6. **Không làm hỏng request** — khối đọc/che request body ở Serilog (`:113-149`) và Log4net (`:103-139`) có try/catch riêng, lỗi thì ghi `SelfLog`/`_logger.Warn` rồi tiếp tục; `Position = 0` reset trong `finally`. Response được `Seek(0)` trước và sau khi đọc rồi mới copy về client.
7. **Log lỗi** — `GlobalExceptionMiddleware.cs:47-80`: chỉ đọc khi body seekable, trong try/catch.
8. **Tham số SQL** — `SqlLoggingHelper.cs:69` dùng chung `IsSensitiveKey` (thêm `otp`).
9. **Phần thêm ngoài spec theo yêu cầu người dùng:** `BuildDeclareStatements` (`SqlLoggingHelper.cs:94`) giờ xuống dòng sau mỗi `DECLARE` (kể cả dòng cuối), và `BaseDbContext.ExecuteLoggedAsync` ghi thêm tên database (`On {Database}`).

## 3. File đã thay đổi
| Đường dẫn | Vai trò |
|---|---|
| `CommonLibs/Logging/SensitiveDataMasker.cs` | Mới: danh sách từ khoá, che body/query, path bị chặn body |
| `CommonLibs/Logging/SerilogExtension.cs` | Dùng masker cho request/response body, query; try/catch riêng cho request body |
| `CommonLibs/Logging/Log4netExtension.cs` | Như Serilog |
| `CommonLibs/Middlewares/GlobalExceptionMiddleware.cs` | Dùng masker cho body và query trong log lỗi |
| `CommonLibs/Logging/SqlLoggingHelper.cs` | Dùng chung từ khoá; `BuildDeclareStatements` xuống dòng sau mỗi `DECLARE` (ngoài spec) |
| `CommonLibs/BaseDbContext/BaseDbContext.cs` | Ngoài spec: thêm tên database vào 3 log SQL (sửa lệch tham số `{Database}`) |

## 4. Thay đổi DB
Không.

## 5. Cách chạy và kiểm tra
- Build/test: `dotnet build BaseRepo.slnx` — người dùng tự chạy. Không có test project nên không có `dotnet test` cho task này.
- Kiểm tra thủ công (AC5, AC6): login, đổi mật khẩu, renew-token (kể cả request lỗi) không có body trong log; request có `?access_token=...` ra `***`; response client không đổi.

## 6. Kết quả kiểm chứng
- Test: người dùng báo đã tự build và test (xem `04-test-report.md`, không có số liệu chi tiết; Claude chưa tự kiểm chứng).
- Review: APPROVE vòng 2 (vòng 1 `REQUEST_CHANGES` vì 1 major đã sửa), xem `05-review.md`. Review chỉ đọc code.
- Lưu ý: hai thay đổi ngoài spec ở mục 2.9 được thêm sau khi review APPROVE nên **chưa qua review**.

## 7. Rủi ro và lưu ý
- Body `application/xml` và `text/plain` trước đây được log, giờ chỉ ghi `[body not logged]` (theo spec).
- Khớp từ khoá theo "chứa", nên key như `footprint` (chứa `otp`) bị che thừa. Chấp nhận.
- `GlobalExceptionMiddleware` cắt body ở 5000 ký tự cố định, không theo `MaxBodyLength`.
- Log SQL `failed` trong `BaseDbContext` không còn kèm tham số và câu SQL, làm mất thông tin debug khi SQL lỗi. Cần xác nhận có chủ ý không.
- Model `gemini-4-hydrogen-medium` bị `agy` cảnh báo "not found", chưa rõ model thực tế đã dùng.
- **Đã gộp với bản N11-1 làm trước (2026-12-13, commit `4639569`, nhánh `feature/N11-1-che-du-lieu-nhay-cam-trong-log`, test bị bỏ qua).** Hai bản gần tương đương; lịch sử bản cũ được giữ qua merge commit, các cải tiến của bản này (try/catch riêng cho đọc body, `IsJsonOrFormContentType`, che rồi mới cắt trong masker) nằm ở commit chồng lên. Tài liệu `03`–`06` của bản cũ bị thay bằng bản này, bản cũ xem trong git history.
- Nhánh gộp: `feature/N11-1-gop-che-log`. Chưa push.

## 8. Việc tồn đọng / đề xuất tiếp theo
- M1 (test project xUnit) rồi thêm unit test cho AC1–AC4 và ca biên: surrogate lẻ, JSON lồng sâu, key trùng, form-urlencoded.
- Xem lại log `failed` của `BaseDbContext`.
- Phần còn lại của N11 (N11-2 → N11-8) chưa làm.

## 9. Liên kết
- Yêu cầu: `../N11-analyzer-do-performance/01-requirement.md` · Spec: `02-coding-spec.md` · Log: `03-implementation-log.md` · Test: `04-test-report.md` · Review: `05-review.md`
