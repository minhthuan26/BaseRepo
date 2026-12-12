# N8-6 — Thông tin hiển thị module · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R9a, R10, R21 · **Phụ thuộc:** N8-1

## 1. Phạm vi
Thêm thông tin hiển thị cho module; chỉ quản trị hệ thống được ghi; URL theo danh sách domain cho phép.

## 2. Ngoài phạm vi
- Ghi đè theo từng Site; import/export các field mới (không thêm vào `HeaderMappings` của import).

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Ghi Module chỉ cho quản trị hệ thống | Admin Site đang có Function `UpdateModule`... sẽ bị 403 | Chủ ý (Q2) |
| `UpdateModule` ghi đè cột | Client cũ chỉ gửi tên sẽ xoá metadata | Chỉ cập nhật field có gửi |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Site/Site.Contract/DTOs/ModuleDTO.cs` | Sửa | Field mới |
| `Base/Site/Site.Domain/Entities/Module.cs` | Sửa | Property mới |
| `Base/Site/Site.Infrastructure/Repositories/ModuleRepository.cs` | Sửa | Create/Update/Get; validate URL |
| `Base/Site/Site.Api/Controllers/ModuleController.cs` | Sửa | Kiểm `IsSystemAdmin()`; `InternalUrl` chỉ trả cho quản trị hệ thống |
| `CommonLibs/Controllers/BaseController.cs` | Sửa | `IsSystemAdmin()` |
| `Base/Site/Site.Infrastructure/DependencyInjection.cs` | Sửa | Bind options |
| `Base/Site/Site.Api/appsettings.json` | Sửa | `SystemAdmins` (cặp SiteId+UserId), `Portal:AllowedDomains` |
| `CommonLibs/Enums/ModuleHostType.cs` | Tạo | `RemoteEntry`, `ExternalLink` |
| `CommonLibs/Options/{SystemAdminOptions,PortalOptions}.cs` | Tạo | Cấu hình |
| `CommonLibs/Utils/UrlAllowlistValidator.cs` | Tạo | Scheme và domain |
| `Base/Site/Site.Api/SQL/N8_6_module_metadata.sql` | Tạo | Cột mới |
| `Base/Site/Site.Api/Site.Api.csproj` | Sửa | `Content Include="SQL\**"` |

## 4. Thay đổi cơ sở dữ liệu
`tbl_Modules` thêm (đều NULL trừ `SortOrder INT DEFAULT 0`): `HostType`, `Url`, `RemoteEntry`, `RemoteName`, `ExposedModule`, `RouteBase`, `Icon`, `Description`.

## 5. API / giao diện
API Module hiện có nhận/trả thêm các field trên và `ApplicationId`, `InternalUrl`. Lỗi mới: 403 không phải quản trị hệ thống; 400 URL ngoài danh sách.

## 6. Tên theo convention
`ModuleHostType`, `SystemAdminOptions`, `PortalOptions`, `UrlAllowlistValidator`.

## 7. Luồng xử lý
Controller kiểm quản trị hệ thống → Repository validate (`Url`/`RemoteEntry` chỉ `http`/`https` và domain cho phép; `InternalUrl` theo `InternalServices:AllowedHosts`) → ghi.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | User ngoài danh sách quản trị tạo/sửa/xoá/import module nhận 403 | Tay |
| AC2 | `javascript:`, domain lạ, `evil-mitalab.vn` khi cho phép `mitalab.vn` bị 400 | Unit |
| AC3 | Cập nhật chỉ tên không xoá metadata đã có | Unit/Tay |
| AC4 | Người thường không thấy `InternalUrl` trong GET module | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
