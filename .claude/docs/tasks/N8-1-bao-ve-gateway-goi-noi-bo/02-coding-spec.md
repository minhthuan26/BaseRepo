# N8-1 — Bảo vệ Gateway và nền gọi API nội bộ · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** `../N8-nen-tang-login-portal-thong-bao/01-requirement.md` (R18–R21) · **Phụ thuộc:** không

## 1. Phạm vi
Mặc định bắt đăng nhập ở Gateway và mọi service (ngoại lệ khai trong code); API nội bộ `/internal/...` đòi khoá nội bộ;
tìm URL nội bộ theo Redis → `tbl_Modules.InternalUrl` → cấu hình; chuyển 2 API nội bộ của `SiteModule` sang `/internal`.

## 2. Ngoài phạm vi
- API nội bộ về phiên/quyền (N8-3). Màn hình/API sửa `InternalUrl` (N8-6). Mã hoá kênh nội bộ.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `AuthorizationMiddleware` (mặc định bắt đăng nhập) | Cả 4 service: action GET không có `[Authorize]` ở AdministrativeUnit, Booking; login/renew/logout ở Gateway | Thêm `[AllowAnonymous]` |
| 2 action nội bộ `SiteModule` | `multi-tenant/tests/test_two_site_isolation.sh` gọi thẳng Site | Đổi URL + header khoá |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `CommonLibs/Middlewares/AuthorizationMiddleware.cs` | Sửa | Endpoint là controller action mà không có `IAllowAnonymous` thì xác thực; endpoint null (swagger) giữ nguyên |
| `CommonLibs/Options/InternalServiceOptions.cs` | Tạo | URL theo service, `AllowedHosts`, `AdvertisedUrl` |
| `CommonLibs/Services/ServiceUrlResolver.cs` | Tạo | Redis → DB (nếu bật) → cấu hình; cache 30 giây; lọc host |
| `CommonLibs/Utils/InternalApiKeyAttribute.cs` | Tạo | Filter so header `X-Internal-Key` với env `INTERNAL_API_KEY` (so sánh thời gian hằng) |
| `CommonLibs/Services/HttpServiceHttpClient.cs` | Sửa | Gửi `X-Internal-Key` theo từng request, không dùng `DefaultRequestHeaders` |
| `CommonLibs/Services/ServiceCollectionExtensions.cs` | Sửa | Đăng ký options, resolver |
| `CommonLibs/Services/ServiceDiscoveryHostedService.cs` | Sửa | Đăng ký `AdvertisedUrl` nếu có |
| `Base/Gateway/Gateway.Api/Utils/RequireAuthProxyConfigFilter.cs` | Tạo | `IProxyConfigFilter`: ép policy mọi route trừ danh sách trắng trong code |
| `Base/Gateway/Gateway.Api/Program.cs` | Sửa | Đăng ký filter |
| `Base/Gateway/Gateway.Api/appsettings.json` | Sửa | Bỏ `AuthorizationPolicy` ở route; thêm `InternalServices` |
| `Base/{Site,AdministrativeUnit}/*.Api/appsettings.json`, `SportsBooking/Booking/Booking.Api/appsettings.json` | Sửa | `InternalServices` |
| `Base/Gateway/Gateway.Api/Controllers/{AuthorizationController,TestGatewayAPIController}.cs` | Sửa | `[AllowAnonymous]` (giữ hành vi) |
| `Base/AdministrativeUnit/AdministrativeUnit.Api/Controllers/{Province,Ward}Controller.cs` | Sửa | `[AllowAnonymous]` trên action đọc |
| `SportsBooking/Booking/Booking.Api/Controllers/{Field,FieldType,PricingRule}Controller.cs` | Sửa | `[AllowAnonymous]` trên action đang ẩn danh |
| `Base/Site/Site.Api/Controllers/SiteModuleController.cs` | Sửa | Bỏ 2 action nội bộ |
| `Base/Site/Site.Api/Controllers/InternalSiteModuleController.cs` | Tạo | `internal/site-module`, `[AllowAnonymous]` + `[InternalApiKey]` |
| `Base/Gateway/Gateway.Api/SQL/N8_1_module_internal_url.sql` | Tạo | Cột mới |
| `CommonLibs/BaseSQL/multi-tenant/tests/test_two_site_isolation.sh` | Sửa | URL và header mới |

> Task này vượt 8 file vì là thay đổi xuyên suốt. Coder không sửa file ngoài danh sách nếu chưa báo lại.

## 4. Thay đổi cơ sở dữ liệu
`tbl_Modules`: thêm `ApplicationId NVARCHAR(100) NULL`, `InternalUrl NVARCHAR(500) NULL` (`IF COL_LENGTH(...) IS NULL`). Nếu N7-1 đã xong thì viết thành migration.

## 5. API / giao diện
| Phương thức | Đường dẫn (cổng nội bộ Site) | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| POST | `/internal/site-module/provision` | `ProvisionSiteModuleInputDTO` | `SiteModuleOutputDTO` | 401 thiếu/sai khoá |
| GET | `/internal/site-module/site/{siteId}` | route | `List<SiteModuleOutputDTO>` | 401 |

`INTERNAL_API_KEY` chưa khai thì mọi `/internal` trả 503, không cho qua.

## 6. Tên theo convention
`InternalServiceOptions`, `IServiceUrlResolver`/`ServiceUrlResolver.ResolveUrl`, `InternalApiKeyAttribute`, `RequireAuthProxyConfigFilter`, `InternalSiteModuleController`.

## 7. Luồng xử lý
Client → Gateway (route bị ép policy) → service (middleware xác thực trừ `[AllowAnonymous]`). Service → service: resolver lấy URL → gọi `/internal/...` kèm khoá.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Xoá mọi `AuthorizationPolicy` trong appsettings, request không token tới `/api/site/role` vẫn 401 | Tay |
| AC2 | Login, renew, logout, GET province/ward, GET booking đang công khai vẫn gọi được không token | Tay |
| AC3 | Action controller mới không gắn attribute nào trả 401 khi không token | Unit/Tay |
| AC4 | `/api/site/site-module/provision` và `/api/site/site-module/site/{id}` qua Gateway không còn chạy action | Tay |
| AC5 | `/internal/...` sai hoặc thiếu khoá trả 401; chưa khai khoá trả 503 | Unit |
| AC6 | Resolver trả URL đúng thứ tự ưu tiên, bỏ qua host ngoài `AllowedHosts` | Unit |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx` (cần M1; chưa có thì verify tay)
