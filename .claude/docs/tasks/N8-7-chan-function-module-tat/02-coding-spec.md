# N8-7 — Site tắt module thì không nạp Function của module đó · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R9b · **Phụ thuộc:** N8-3, N8-5

## 1. Phạm vi
Một câu SQL lấy Function dùng chung, loại Function thuộc module đang tắt; bật/tắt xoá cache quyền user trong Site; không cho tắt module hệ thống.

## 2. Ngoài phạm vi
- Chặn action đọc không có `[RequireFunction]`.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Query Function | Login, renew, auth context | Dùng chung |
| Tắt module chứa quản lý user/`ToggleSiteModule` | Site tự khoá mình | Cấm tắt module hệ thống |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `CommonLibs/Utils/UserFunctionQuery.cs` | Tạo | SQL dùng chung |
| `Base/Gateway/Gateway.Infrastructure/Repositories/AuthorizationRepository.cs` | Sửa | Login, renew, auth context dùng query chung |
| `CommonLibs/Services/SessionService.cs` | Sửa | Nhánh DB dùng query chung |
| `Base/Site/Site.Infrastructure/Repositories/SiteModuleRepository.cs` | Sửa | Xoá cache user của Site; cấm tắt module hệ thống |
| `Base/Site/Site.Infrastructure/Repositories/ModuleRepository.cs` | Sửa | Đổi Status module cũng xoá cache |
| `Base/Site/Site.Api/appsettings.json` | Sửa | `Portal:ProtectedModules` |
| `CommonLibs/Options/PortalOptions.cs` | Sửa | `ProtectedModules` |

## 4. Thay đổi cơ sở dữ liệu
Không.

## 5. API / giao diện
`PUT /api/site/site-module/toggle`: thêm lỗi 400 khi tắt module nằm trong `ProtectedModules`.

## 6. Tên theo convention
`UserFunctionQuery`.

## 7. Luồng xử lý
Query lọc bằng `NOT EXISTS` (module của Function có dòng `tbl_Site_Module` đang tắt hoặc Module `Status <> 1`). **Không** `INNER JOIN` qua catalog, để Function chưa có catalog không bị mất.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Tắt module: request kế tiếp gọi action của module đó nhận 403, không cần đăng nhập lại | Tay |
| AC2 | Bật lại thì gọi được | Tay |
| AC3 | Site khác không bị ảnh hưởng | Tay |
| AC4 | Tắt module hệ thống trả 400 | Unit/Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
