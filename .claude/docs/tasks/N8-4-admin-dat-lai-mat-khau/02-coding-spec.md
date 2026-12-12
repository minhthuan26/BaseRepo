# N8-4 — Admin đặt lại mật khẩu · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R7, R24 · **Phụ thuộc:** N8-2, N8-3

## 1. Phạm vi
API đặt lại mật khẩu cho user cùng Site; đặt lại thì huỷ phiên và mở khoá tạm.

## 2. Ngoài phạm vi
- Quên mật khẩu tự phục vụ, gửi email, bắt đổi mật khẩu ở lần đăng nhập kế, sửa API `ChangePassword` hiện có (API này không kiểm người gọi: đề xuất mã roadmap riêng).

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `IUserRepository` thêm method | Chỉ `UserRepository` implement | Có |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Gateway/Gateway.Contract/DTOs/UserDTO.cs` | Sửa | `ResetPasswordInputDTO` |
| `Base/Gateway/Gateway.Application/Interfaces/IUserRepository.cs` | Sửa | `ResetPassword` |
| `Base/Gateway/Gateway.Infrastructure/Repositories/UserRepository.cs` | Sửa | Mã hoá như `CreateUser`, lọc SiteId, huỷ phiên |
| `Base/Gateway/Gateway.Application/Features/User/ResetPassword/{ResetPasswordCommand,ResetPasswordCommandHandler}.cs` | Tạo | Command |
| `Base/Gateway/Gateway.Api/Controllers/UserController.cs` | Sửa | Action |
| `Base/Gateway/Gateway.Api/SQL/N8_4_reset_password_function.sql` | Tạo | Seed Function `ResetPassword` |

## 4. Thay đổi cơ sở dữ liệu
Chỉ seed Function `ResetPassword` (13 ký tự, vừa `VARCHAR(20)`).

## 5. API / giao diện
| Phương thức | Đường dẫn | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| PUT | `/api/user/{userId}/reset-password` `[RequireFunction("ResetPassword")]` | `{ NewPassword }` | `Response<bool>` | 400 rỗng; 404 không thuộc Site |

## 6. Tên theo convention
`ResetPasswordCommand`, `[User_Repo_ResetPassword-NN]`.

## 7. Luồng xử lý
Controller → Mediator → Repository: kiểm user thuộc `site_id` của token → mã hoá → `SessionId = NULL`, đếm sai = 0, `RefreshToken = NULL` → xoá cache phiên.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Đăng nhập được bằng mật khẩu mới, mật khẩu cũ 401 | Tay |
| AC2 | Token đang dùng của user đó bị từ chối ngay | Tay |
| AC3 | Không đặt lại được user Site khác (404) | Unit/Tay |
| AC4 | Không có Function `ResetPassword` trả 403; mật khẩu không xuất hiện trong log | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
