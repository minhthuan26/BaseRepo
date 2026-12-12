# N8-12 — Nhận thông báo từ RabbitMQ, ngắt kết nối phiên cũ · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R16, R17, mục 6 (RabbitMQ) · **Phụ thuộc:** N8-10

## 1. Phạm vi
Consumer queue durable, bỏ qua thông điệp trùng, thông điệp lỗi vào dead-letter; RabbitMQ chết không chặn khởi động; ngắt kết nối hub của phiên bị huỷ trong ≤60 giây.

## 2. Ngoài phạm vi
- Thư viện publish cho module nghiệp vụ (ghi mẫu trong handover); đổi sang exchange topic.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `ServiceCollectionExtensions`, `ServiceDiscoveryHostedService` | Khởi động cả 4 service | Verify khởi động khi RabbitMQ tắt |
| `BaseRabbitMQConsumer` | Chưa thấy class kế thừa | Không |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `CommonLibs/Services/BaseRabbitMQConsumer.cs` | Sửa | Dùng `RabbitMqConnectionString`, dead-letter, không requeue vô hạn |
| `CommonLibs/Services/ServiceCollectionExtensions.cs` | Sửa | Kết nối RabbitMQ không chặn khởi động |
| `CommonLibs/Services/ServiceDiscoveryHostedService.cs` | Sửa | Cảnh báo và thử lại, không ném timeout |
| `CommonLibs/DTOs/NotificationMessageDTO.cs` | Tạo | `MessageId`, `SiteId`, đích, nội dung |
| `Base/Notification/Notification.Infrastructure/Messaging/NotificationConsumer.cs` | Tạo | Tạo scope, gọi `SendNotificationCommand` |
| `Base/Notification/Notification.Infrastructure/DependencyInjection.cs` | Sửa | DI |
| `Base/Notification/Notification.Api/Services/{HubConnectionRegistry,SessionRevocationWorker}.cs` | Tạo | Map `sid` ↔ kết nối; 30 giây kiểm, `Abort()` |
| `Base/Notification/Notification.Api/Hubs/NotificationHub.cs` | Sửa | Ghi/bỏ registry |
| `Base/Notification/Notification.Api/Program.cs` | Sửa | Đăng ký hosted service |
| `Base/Notification/Notification.Api/SQL/N8_12_message_id.sql` | Tạo | Cột và unique index |

## 4. Thay đổi cơ sở dữ liệu
`Notification.MessageId NVARCHAR(64) NULL`; unique `(SiteId, MessageId)` có filter `MessageId IS NOT NULL`. Sự kiện `Persist = false` chống trùng bằng key Redis TTL 1 giờ.

## 5. API / giao diện
Queue `notification.send`, dead-letter `notification.send.dead`. Body JSON theo `NotificationMessageDTO`.

## 6. Tên theo convention
`NotificationConsumer`, `HubConnectionRegistry`, `SessionRevocationWorker`.

## 7. Luồng xử lý
Nhận → parse (lỗi: dead-letter) → đã có `MessageId` thì ack → gửi → ack. Lỗi tạm (DB) thử lại có giới hạn 3 lần rồi dead-letter.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Gửi cùng `MessageId` 2 lần chỉ 1 thông báo | Tay |
| AC2 | JSON sai vào dead-letter, không lặp | Tay |
| AC3 | Notification tắt, gửi, bật lại: nhận được | Tay |
| AC4 | RabbitMQ tắt: 4 service vẫn khởi động, đăng nhập được | Tay |
| AC5 | Đăng nhập nơi khác: kết nối hub cũ đóng trong ≤60 giây | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
