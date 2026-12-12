# N8-8 — API "module của tôi" · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R8, R9, R11, R21 · **Phụ thuộc:** N8-6, N8-7

## 1. Phạm vi
Trả module user được thấy, kèm Screen và FunctionId; script dữ liệu mẫu cho dev.

## 2. Ngoài phạm vi
- FE; sắp xếp/ghim theo user; sửa `FunctionId VARCHAR(20)` (đề xuất mã riêng).

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Chỉ thêm mới | `site-route` đã bao `/api/site/portal/...` | Không sửa Gateway |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Site/Site.Contract/DTOs/PortalDTO.cs` | Tạo | Module, Screen, FunctionId (không có `InternalUrl`) |
| `Base/Site/Site.Application/Interfaces/IPortalRepository.cs` | Tạo | `GetMyModules` |
| `Base/Site/Site.Application/Features/Portal/GetMyModules/{GetMyModulesQuery,GetMyModulesQueryHandler}.cs` | Tạo | Query |
| `Base/Site/Site.Infrastructure/Repositories/PortalRepository.cs` | Tạo | Theo R8 |
| `Base/Site/Site.Api/Controllers/PortalController.cs` | Tạo | `api/portal` |
| `Base/Site/Site.Infrastructure/DependencyInjection.cs` | Sửa | DI |
| `Base/Site/Site.Api/SQL/N8_8_portal_sample_seed.sql` | Tạo | Module/Screen/Function/Role mẫu, chỉ cho dev |

## 4. Thay đổi cơ sở dữ liệu
Chỉ seed mẫu (chạy lại được, không chạy ở production).

## 5. API / giao diện
| Phương thức | Đường dẫn | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| GET | `/api/site/portal/my-modules` | token | `List<PortalModuleOutputDTO>` theo `SortOrder`, `ModuleName` | 401 |

## 6. Tên theo convention
`PortalModuleOutputDTO`, `PortalScreenOutputDTO`, `GetMyModulesQuery`, `PortalController`.

## 7. Luồng xử lý
`UserId`, `SiteId` lấy từ claim → join User_Role → Role_Function → Function → Screen → Module, lọc Status và `tbl_Site_Module` bật → bỏ module chưa khai `HostType`+URL/`RemoteEntry` → ráp cây trong C#, không N+1.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | User chỉ có Function của Kho máu chỉ thấy Kho máu, chỉ có Screen/Function của mình | Tay |
| AC2 | Admin Site không có Function thì danh sách rỗng | Tay |
| AC3 | Module tắt ở Site hoặc thiếu URL không xuất hiện | Tay |
| AC4 | Response không chứa `InternalUrl` | Unit/Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
