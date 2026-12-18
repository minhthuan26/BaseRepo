# N11-1 — Che dữ liệu nhạy cảm trong log · Implementation Log

- **Người thực hiện:** Antigravity (agy, job `mxt9qeun_0nyom8`) · **Ngày:** 2026-12-19 · **Vòng:** 1
- **Commit gốc:** `6ff771a` (master, working tree sạch trước khi giao)
- **Ghi chú gộp:** sau đó phát hiện nhánh `feature/N11-1-che-du-lieu-nhay-cam-trong-log` (commit `4639569`, 2026-12-13) đã có một bản N11-1 tương đương. Hai bản được gộp ở nhánh `feature/N11-1-gop-che-log`; xem `06-handover.md` mục 7.

## 1. File đã tạo/sửa
| Đường dẫn | Tạo/Sửa | Tóm tắt |
|---|---|---|
| `CommonLibs/Logging/SensitiveDataMasker.cs` | Tạo | Static class: danh sách từ khoá (`password/token/secret/authorization/apikey/connectionstring/otp`), `IsSensitiveKey`, `IsBodyLoggingDisabled`, `MaskBody` (JSON đệ quy + form-urlencoded), `MaskQueryString`, `TrimBody`, `IsJsonOrFormContentType` |
| `CommonLibs/Logging/SerilogExtension.cs` | Sửa | Bỏ body request/response với path nhạy cảm; che rồi mới `TrimBody`; che query; xoá `TrimBody`/`IsLoggableContentType` cục bộ |
| `CommonLibs/Logging/Log4netExtension.cs` | Sửa | Như Serilog |
| `CommonLibs/Middlewares/GlobalExceptionMiddleware.cs` | Sửa | Không đọc body khi path nhạy cảm; che + cắt body; che query |
| `CommonLibs/Logging/SqlLoggingHelper.cs` | Sửa | Bỏ mảng `SensitiveNames` riêng, dùng `SensitiveDataMasker.IsSensitiveKey` (thêm `otp`) |

## 2. Quyết định kỹ thuật
- Thứ tự: che trước, cắt độ dài sau (đáp ứng AC3, trường mật khẩu ở cuối body dài vẫn bị che).
- JSON hỏng hoặc content type khác JSON/form → `[body not logged]` (AC4).
- Path nhạy cảm so khớp bằng `EndsWith`, không phân biệt hoa thường, nên tiền tố Gateway vẫn khớp.
- Model yêu cầu `gemini-4-hydrogen-medium` có trong `antigravity_models`, nhưng `agy` cảnh báo "not found in agy models output". **Chưa rõ job chạy bằng model nào** (có thể model mặc định).

## 3. Điểm lệch so với spec
- Không có lệch. Lưu ý thay đổi hành vi: content type `application/xml` và `text/plain` trước đây được log body, nay ghi `[body not logged]` (đúng mục 7 bước 4 của spec).
- `GlobalExceptionMiddleware`: nhánh đọc `context.Items["RequestBody"]` không có nơi nào gán (grep), giữ nguyên như cũ.

## 4. Kết quả build
- `dotnet build BaseRepo.slnx`: **chưa chạy** — người dùng tự build và test. Chưa có xác nhận build xanh.

## 5. Việc cần chú ý cho Tester / Reviewer
- Diff đã đối chiếu: đúng 5 file trong danh sách được phép, không có file ngoài phạm vi.
- AC1–AC4 là unit test; repo chưa chắc có test project (spec ghi "cần M1"), nếu chưa có thì test tay.
- AC5/AC6 test tay: login, đổi mật khẩu, renew-token (kể cả request lỗi) không có body trong log; response client không đổi.
- `MaskBody` chạy trên response body của mọi API: kiểm tra stream trả về client không bị đổi (Seek về 0 trước khi copy).
