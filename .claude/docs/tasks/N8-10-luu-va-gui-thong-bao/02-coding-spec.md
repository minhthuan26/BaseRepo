# N8-10 — Lưu, gửi, đọc thông báo · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R12–R15 · **Phụ thuộc:** N8-9

## 1. Phạm vi
Gửi tới user/Role/Site/module (thông báo có lưu, hoặc sự kiện chỉ đẩy); danh sách, số chưa đọc, đánh dấu đã đọc.

## 2. Ngoài phạm vi
- Channel (N8-11), RabbitMQ (N8-12), tự xoá thông báo cũ, màn hình quản lý khoá API.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Đọc bảng user/quyền của `BaseRepo` | Đổi schema RBAC sau này phải rà Notification | Ghi trong handover |

## 3. File được phép tạo/sửa
Gốc `N` = `Base/Notification/Notification`.

| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `N.Api/SQL/BaseNotification.sql` | Tạo | Bảng, seed `SendNotification` |
| `N.Api/Notification.Api.csproj` | Sửa | `Content Include="SQL\**"` |
| `N.Domain/Entities/{Notification,NotificationRecipient}.cs` | Tạo | Entity |
| `N.Contract/DTOs/NotificationDTO.cs` | Tạo | Input/Output/Filter |
| `N.Application/Interfaces/{INotificationRepository,IRecipientRepository,INotificationPusher}.cs` | Tạo | Hợp đồng |
| `N.Application/Features/Notification/{SendNotification,GetMyNotifications,GetUnreadCount,MarkNotificationRead,MarkAllNotificationsRead}/` | Tạo | Command/Query + Handler |
| `N.Application/Mappings/NotificationMapping.cs` | Sửa | Map |
| `N.Infrastructure/Repositories/{NotificationRepository,RecipientRepository}.cs` | Tạo | Dapper |
| `N.Infrastructure/DependencyInjection.cs` | Sửa | DI |
| `N.Api/Controllers/NotificationController.cs` | Tạo | REST |
| `N.Api/Services/SignalRNotificationPusher.cs` | Tạo | `IHubContext` |
| `N.Api/Utils/ApiKeyAttribute.cs` | Tạo | Khoá từ env, gắn SiteId |
| `N.Api/Program.cs` | Sửa | DI pusher, khoá |
| `Base/Gateway/Gateway.Api/Utils/RequireAuthProxyConfigFilter.cs` | Sửa | Route `external-send` vào danh sách trắng |
| `Base/Gateway/Gateway.Api/appsettings.json` | Sửa | Route `external-send` |

## 4. Thay đổi cơ sở dữ liệu
`Notification` (`AutoId`, `SiteId`, `Title`, `Body`, `Data`, `SourceModuleId`, `TargetType`, `TargetId` + audit), `NotificationRecipient` (`AutoId`, `NotificationId`, `UserAutoId`, `ReadDate` + audit), index theo (`UserAutoId`, `ReadDate`).

## 5. API / giao diện
| Phương thức | Đường dẫn `/api/notification/notification` | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| POST | `/send` `[RequireFunction("SendNotification")]` | `{ TargetType, TargetId, Title, Body, Data, Persist }` | số người nhận | 400, 403 |
| POST | `/external-send` (`X-Api-Key`, ẩn danh với JWT) | như trên | như trên | 401 |
| GET | `/my`, `/unread-count` | filter | danh sách, số | 401 |
| PUT | `/{autoId}/read`, `/read-all` | | bool | 404 không phải của mình |

Sự kiện hub: `notification`, `event`.

## 6. Tên theo convention
Theo bảng trên; namespace `Notification` trùng tên entity, dùng alias `NotificationEntity`.

## 7. Luồng xử lý
SiteId từ claim hoặc từ khoá API (không nhận từ body) → tính người nhận active tại thời điểm gửi → `Persist` thì lưu trong transaction (bulk) → đẩy tới `user:{autoId}`. Không log `Body`/`Data`.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Gửi theo user, Role, Site, module đến đúng người, không sang Site khác | Tay |
| AC2 | Người offline thấy khi gọi `/my`; số chưa đọc đúng | Tay |
| AC3 | `Persist = false` không tạo bản ghi | Unit |
| AC4 | Không đọc/đánh dấu được thông báo người khác | Unit/Tay |
| AC5 | Khoá API sai trả 401; không có người nhận trả 0 | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
