# N8-11 — Channel · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** phần 4.3 bước 6, R12, R13 · **Phụ thuộc:** N8-10

## 1. Phạm vi
CRUD channel theo Site, thêm/gỡ thành viên, gửi thông báo tới channel; module đăng ký channel bằng khoá API.

## 2. Ngoài phạm vi
- Chat giữa thành viên; user tự tham gia/rời channel.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `TargetType` thêm `Channel` | `RecipientRepository` | Có |

## 3. File được phép tạo/sửa
Gốc `N` = `Base/Notification/Notification`.

| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `N.Api/SQL/N8_11_channel.sql` | Tạo | 2 bảng, seed Function |
| `N.Domain/Entities/{Channel,ChannelMember}.cs` | Tạo | Entity |
| `N.Contract/DTOs/ChannelDTO.cs` | Tạo | DTO |
| `N.Application/Interfaces/IChannelRepository.cs` | Tạo | Hợp đồng |
| `N.Application/Features/Channel/{CreateChannel,UpdateChannel,DeleteChannel,GetChannelById,GetAllChannels,AddChannelMember,RemoveChannelMember}/` | Tạo | Command/Query + Handler |
| `N.Application/Mappings/NotificationMapping.cs` | Sửa | Map |
| `N.Infrastructure/Repositories/ChannelRepository.cs` | Tạo | Dapper, lọc SiteId |
| `N.Infrastructure/Repositories/RecipientRepository.cs` | Sửa | Người nhận theo channel |
| `N.Infrastructure/DependencyInjection.cs` | Sửa | DI |
| `N.Api/Controllers/ChannelController.cs` | Tạo | REST + đăng ký bằng khoá API |
| `Base/Gateway/Gateway.Api/Utils/RequireAuthProxyConfigFilter.cs` | Sửa | Route đăng ký ngoài |
| `Base/Gateway/Gateway.Api/appsettings.json` | Sửa | Route đăng ký ngoài |

## 4. Thay đổi cơ sở dữ liệu
`Channel` (`SiteId`, `ChannelId`, `ChannelName`; `UNIQUE (SiteId, ChannelId)`), `ChannelMember` (`ChannelAutoId`, `UserAutoId`).

## 5. API / giao diện
`/api/notification/channel`: CRUD chuẩn; `POST|DELETE /{channelId}/member/{userId}`; `POST /register` (`X-Api-Key`, gọi lại không tạo trùng). Function: `CreateChannel`, `UpdateChannel`, `DeleteChannel`, `ManageChannelMember` (19 ký tự).

## 6. Tên theo convention
`Channel`, `ChannelMember`, `ChannelController`, `[Channel_Repo_{Method}-NN]`.

## 7. Luồng xử lý
Mọi thao tác lọc theo SiteId; thành viên phải cùng Site; gửi tới channel đi qua `SendNotification`.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | CRUD đúng trong Site; Site khác không thấy | Tay |
| AC2 | Không thêm được user Site khác | Unit/Tay |
| AC3 | Gửi tới channel chỉ thành viên hiện tại nhận | Tay |
| AC4 | `register` gọi 2 lần chỉ có 1 channel | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
