# N11-1 — Che dữ liệu nhạy cảm trong log · Implementation Log

- **Người thực hiện:** Antigravity (`agy` qua MCP, yêu cầu model `gemini-4-hydrogen-medium`, job `mxkryyn5_do2l3t`) · **Ngày:** 2026-12-13 · **Vòng:** 1
- **Nhánh:** `feature/N11-1-che-du-lieu-nhay-cam-trong-log` · **Commit gốc:** `aca70bf`
- **Lưu ý model:** MCP server cảnh báo không tìm thấy `gemini-4-hydrogen-medium` trong `agy models`, dù id này có trong danh sách. Tham số `--model` đã được truyền; chưa xác nhận được model thực tế đã chạy.

## 1. File đã tạo/sửa
| Đường dẫn | Tạo/Sửa | Tóm tắt |
|---|---|---|
| `CommonLibs/Logging/SensitiveDataMasker.cs` | Tạo | Danh sách từ khoá, `MaskBody`, `MaskQueryString`, `IsBodyLoggingDisabled` |
| `CommonLibs/Logging/SerilogExtension.cs` | Sửa | Che rồi mới cắt; che query; bỏ body của path nhạy cảm |
| `CommonLibs/Logging/Log4netExtension.cs` | Sửa | Như trên |
| `CommonLibs/Middlewares/GlobalExceptionMiddleware.cs` | Sửa | Như trên cho body và query |
| `CommonLibs/Logging/SqlLoggingHelper.cs` | Sửa | Dùng danh sách từ khoá chung (thêm `otp`) |

## 2. Quyết định kỹ thuật
- Body có content type không phải JSON / form-urlencoded ghi `[body not logged]`.
- `QueryString` trong log không còn dấu `?` ở đầu.

## 3. Điểm lệch so với spec
- `GlobalExceptionMiddleware` cắt body ở 5000 ký tự cố định (bằng mặc định của `TrimBody`), không đọc `LoggingOptions.MaxBodyLength`.

## 4. Kết quả build
- `dotnet build BaseRepo.slnx` (Claude chạy lại): ✅ 0 Error. Build lại `CommonLibs` với `--no-incremental`: không có warning từ 5 file trên.

## Vòng sửa 1 (sau review, `agy` job `mxks7c9j_c0dsjc`)
- `SensitiveDataMasker.MaskJson` bắt `Exception` (JSON trùng key ném `ArgumentException`).
- `SerilogExtension` / `Log4netExtension`: đọc response body vào biến tạm, chỉ gán kết quả đã che và cắt.
- Claude build lại: ✅ 0 Error. Review vòng 2: APPROVE.

## 5. Việc cần chú ý cho Tester / Reviewer
- Bước Test **bỏ qua theo yêu cầu người dùng**: AC1–AC6 chưa được kiểm chứng khi chạy.
- Nghi ngờ (Claude đọc diff, chưa chạy): `MaskJson` chỉ bắt `JsonException`; JSON trùng key có thể ném `ArgumentException` từ `JsonObject`, và trong `SerilogExtension` / `Log4netExtension` request body được che trước `next()`.
