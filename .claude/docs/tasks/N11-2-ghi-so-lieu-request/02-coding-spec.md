# N11-2 — Ghi số liệu mỗi request và chuyển correlation id · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R5–R9, R11 · **Phụ thuộc:** N11-1, sau N8

## 1. Phạm vi
Mỗi service ghi đúng một dòng số liệu cho mỗi request vào file riêng `Logs/metrics/apimetric-.json`, không phụ thuộc Serilog hay Log4net. Gateway chuyển `X-Correlation-ID` xuống service.

## 2. Ngoài phạm vi
- Đẩy lên Elasticsearch (N11-3), đo SQL, đổi nội dung log hiện có.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Middleware mới đứng đầu pipeline | Mọi service | Thêm một dòng trong `Program.cs` |
| Set `X-Correlation-ID` vào request header | `SerilogExtension`, `GlobalExceptionMiddleware`, YARP đọc được giá trị này | Không cần sửa |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `CommonLibs/Logging/ApiMetricsExtension.cs` | Tạo | `UseApiMetrics()`: middleware + logger Serilog riêng (file sink, `CompactJsonFormatter`) |
| `CommonLibs/Options/ApiMetricsOptions.cs` | Tạo | `Enabled`, `ServiceName`, `Path`, `RetainedFileCountLimit` |
| `Program.cs` của Gateway, Site, AdministrativeUnit, Booking, Notification | Sửa | `app.UseApiMetrics()` trước `UseDynamicLogging()` |
| `appsettings.json` của 5 service trên | Sửa | Section `ApiMetrics` |

## 4. Thay đổi cơ sở dữ liệu
Không. Không thêm package.

## 5. API / giao diện
Không đổi. Dòng số liệu gồm: `@t` (UTC), `Service`, `MachineName`, `Method`, `Route`, `StatusCode`, `ElapsedMs`, `SiteId`, `UserId`, `CorrelationId`, `IsProxied` (Gateway chuyển tiếp qua YARP).

## 6. Tên theo convention
`ApiMetricsExtension`, `ApiMetricsOptions`.

## 7. Luồng xử lý
1. Request chưa có `X-Correlation-ID` → sinh mới, gán vào **request** header.
2. Bỏ qua path swagger, health.
3. Bấm giờ, `await next()` trong `try/finally`.
4. `Route` = `RoutePattern.RawText` của endpoint (không có → `unmatched`); không bao giờ ghi path thô.
5. `SiteId` = claim `site_id`, `UserId` = claim `id`/`NameIdentifier` của `context.User` đã xác thực; không đọc header `X-Site-Id`/`X-User-Id`.
6. `IsProxied = true` khi endpoint là route YARP; request Gateway tự xử lý (đăng nhập, user) là `false`.
7. Ghi dòng số liệu; lỗi ghi được bắt và không làm hỏng request.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Gọi `GET /api/role/{id}` ghi đúng một dòng, `Route` là template, không chứa id | Tay |
| AC2 | Request anonymous có header giả `X-Site-Id` ghi `SiteId` rỗng | Unit/Tay |
| AC3 | Request qua Gateway: dòng ở Gateway và ở service cùng `CorrelationId` | Tay |
| AC4 | Request ném exception và request 401/403 vẫn được ghi với status đúng | Tay |
| AC5 | Thư mục ghi không có quyền: API vẫn trả bình thường | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
