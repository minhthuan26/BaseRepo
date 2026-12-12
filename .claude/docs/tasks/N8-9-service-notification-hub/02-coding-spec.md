# N8-9 — Service Notification và SignalR hub · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** phần 4.3 bước 1, R18, R25 · **Phụ thuộc:** N8-1, N8-3

## 1. Phạm vi
Service `Base/Notification` (port 8004, 5 layer, DB `BaseRepo`), hub `/hubs/notification` có xác thực, route qua Gateway, che `access_token` trong log.

## 2. Ngoài phạm vi
- Lưu/gửi thông báo (N8-10), channel (N8-11), RabbitMQ và ngắt phiên (N8-12), backplane.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Middleware đọc token từ query cho `/hubs` | Cả 4 service dùng chung | Chỉ áp cho path `/hubs` |
| Hàm che query trong log | Log của 4 service | Có |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Notification/Notification.{Api,Application,Contract,Domain,Infrastructure}/*.csproj` | Tạo | 5 project |
| `Base/Notification/Notification.Api/{Program.cs,appsettings.json,appsettings.Serilog.json,log4net.config,Properties/launchSettings.json,Utils/AddRequiredHeaderParameter.cs}` | Tạo | Theo khuôn Site |
| `Base/Notification/Notification.Api/Hubs/NotificationHub.cs` | Tạo | `[Authorize]`, vào nhóm `user:{autoId}`, `site:{siteId}` |
| `Base/Notification/Notification.Application/Mappings/NotificationMapping.cs` | Tạo | AutoMapper |
| `Base/Notification/Notification.Infrastructure/{DBContext/NotificationDbContext.cs,DependencyInjection.cs}` | Tạo | DbContext, DI |
| `BaseRepo.slnx` | Sửa | 5 project |
| `Base/Gateway/Gateway.Api/{appsettings.json,appsettings.Serilog.json,Program.cs}` | Sửa | Cluster, route `/api/notification`, `/hubs`, swagger; hạ log `Yarp` |
| `Base/Gateway/Gateway.Api/Utils/RequireAuthProxyConfigFilter.cs` | Sửa | Swagger route mới vào danh sách trắng |
| `CommonLibs/Middlewares/AuthorizationMiddleware.cs` | Sửa | `/hubs`: token từ query, không đòi X-Device |
| `CommonLibs/Logging/{SensitiveHeaderMasker,SerilogExtension,Log4netExtension}.cs`, `CommonLibs/Middlewares/GlobalExceptionMiddleware.cs` | Sửa | Che `access_token` |

## 4. Thay đổi cơ sở dữ liệu
Không. Mật khẩu DB trong appsettings mới phải mã hoá theo `ApplicationName`/`ApplicationId` của service; không commit giá trị thô.

## 5. API / giao diện
Hub `/hubs/notification?access_token=...` (qua Gateway). Lỗi 401 khi thiếu/sai token hoặc phiên bị thay.

## 6. Tên theo convention
`NotificationHub`, `NotificationDbContext`, `NotificationMapping`, namespace `Notification.*`.

## 7. Luồng xử lý
FE → Gateway (WebSocket, YARP proxy sẵn) → Notification: middleware lấy token từ query, kiểm `sid` → hub vào nhóm user và Site. Người nhận theo Role/module do server tính lúc gửi (N8-10), không dựng nhóm Role. Không cần NuGet mới.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Kết nối hub qua Gateway bằng token hợp lệ thành công (WebSocket) | Tay |
| AC2 | Không token, token sai, phiên bị thay: bị từ chối | Tay |
| AC3 | Log của Gateway và Notification không chứa token | Tay |
| AC4 | `access_token` trên query không có tác dụng ở path ngoài `/hubs` | Unit/Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
