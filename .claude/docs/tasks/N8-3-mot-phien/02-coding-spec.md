# N8-3 — Mỗi tài khoản một phiên, kiểm phiên và quyền liên service · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R4, R7, R22 · **Phụ thuộc:** N8-1, N8-2

## 1. Phạm vi
Claim `sid`; đăng nhập mới huỷ phiên cũ; cả 4 service kiểm `sid` mỗi request; khi không có cache thì Gateway/Site đọc DB,
AdministrativeUnit/Booking hỏi API nội bộ của Gateway (sửa luôn lỗi có sẵn: hai service này query bảng không tồn tại).

## 2. Ngoài phạm vi
- Nhiều phiên/thiết bị, màn hình quản lý phiên, ngắt kết nối hub (N8-12).

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `AuthorizationMiddleware` | Mọi request có đăng nhập của 4 service | Verify cả 4 |
| Token cũ không có `sid` | Mọi user đang đăng nhập | Phải đăng nhập lại sau khi triển khai |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Gateway/Gateway.Infrastructure/Repositories/AuthorizationRepository.cs` | Sửa | Sinh `sid`; logout so `sid` rồi mới huỷ; `GetAuthContext` |
| `Base/Gateway/Gateway.Domain/Entities/User.cs` | Sửa | `SessionId` |
| `Base/Gateway/Gateway.Infrastructure/Repositories/UserRepository.cs` | Sửa | Huỷ phiên khi Delete, đổi Status, đổi mật khẩu, Import |
| `CommonLibs/Middlewares/AuthorizationMiddleware.cs` | Sửa | Kiểm `sid`; 401 mã riêng; 503; bỏ query quyền trực tiếp, dùng `ISessionService` |
| `CommonLibs/Services/SessionService.cs` | Tạo | Redis → DB hoặc API nội bộ, theo cấu hình |
| `CommonLibs/Utils/UserSessionCache.cs` | Tạo | Khoá `auth:session:{autoId}` |
| `CommonLibs/Services/ServiceCollectionExtensions.cs` | Sửa | Đăng ký; Redis `abortConnect=false` |
| `CommonLibs/Utils/RedisHelper.cs` | Sửa | Redis chết không làm sập request/khởi động |
| `Base/Gateway/Gateway.Api/Controllers/InternalAuthController.cs` | Tạo | API nội bộ auth context |
| `Base/Gateway/Gateway.Application/Features/Authorization/GetAuthContext/{GetAuthContextQuery,GetAuthContextQueryHandler}.cs` | Tạo | Query |
| `Base/Gateway/Gateway.Application/Interfaces/IAuthorizationRepository.cs` | Sửa | `GetAuthContext` |
| `Base/Gateway/Gateway.Contract/DTOs/AuthorizationDTO.cs` | Sửa | `AuthContextOutputDTO` |
| `Base/{Gateway,Site,AdministrativeUnit}/*.Api/appsettings.json`, `SportsBooking/Booking/Booking.Api/appsettings.json` | Sửa | `Session:Source` = `Database` hoặc `Gateway` |
| `Base/Gateway/Gateway.Api/SQL/N8_3_user_session.sql` | Tạo | Cột `SessionId` |

## 4. Thay đổi cơ sở dữ liệu
`tbl_Users`: `SessionId NVARCHAR(64) NULL`.

## 5. API / giao diện
| Phương thức | Đường dẫn | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| GET | `/internal/auth/context/{autoId}` (Gateway) | route + `X-Internal-Key` | `{ SessionId, Roles, Functions }` | 401 khoá, 404 |
| (mọi API cần đăng nhập) | | | | 401 mã `SESSION_REPLACED`; 503 không kiểm được |

## 6. Tên theo convention
`ISessionService`/`SessionService`, `UserSessionCache`, `GetAuthContextQuery`, `InternalAuthController`.

## 7. Luồng xử lý
Login: ghi `SessionId` vào DB rồi Redis (Redis lỗi vẫn đăng nhập được) → middleware: đọc Redis → thiếu thì nguồn theo cấu hình → ghi lại Redis → so `sid`.
Logout ẩn danh nên phải so `sid` trong token với DB, không để token cũ logout phiên mới. `IRedisService` phải resolve có bắt lỗi, không inject thẳng vào `Invoke`.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Đăng nhập lần 2, token lần 1 nhận 401 `SESSION_REPLACED` ở cả 4 service | Tay |
| AC2 | Logout, xoá user, đổi mật khẩu: token cũ bị từ chối ngay | Tay |
| AC3 | Token cũ gọi logout không huỷ được phiên mới | Unit/Tay |
| AC4 | Xoá key Redis rồi gọi API Booking có đăng nhập: trả đúng, không 500 | Tay |
| AC5 | Tắt Redis: Gateway vẫn xác thực được; Gateway tắt và không có cache: Booking trả 503 | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
