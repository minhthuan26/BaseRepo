# N8-2 — Khoá đăng nhập sai và chặn user không active · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R1–R3 · **Phụ thuộc:** N8-1

## 1. Phạm vi
Sai 5 lần liên tiếp khoá 15 phút (cấu hình được); chỉ `Status = 1` được đăng nhập; API Admin mở khoá.

## 2. Ngoài phạm vi
- Giới hạn theo IP, CAPTCHA, đổi cách lưu mật khẩu.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `AuthorizationRepository.Login` | Chỉ `LoginCommandHandler` | Không |
| `tbl_Users` thêm cột | Site dùng chung bảng; `Select *` map vào `User` | Thêm property |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Gateway/Gateway.Infrastructure/Repositories/AuthorizationRepository.cs` | Sửa | Tra user theo UserId+SiteId rồi mới so mật khẩu; đếm, khoá, lọc Status |
| `Base/Gateway/Gateway.Domain/Entities/User.cs` | Sửa | `FailedLoginCount`, `LockoutEndDate` |
| `Base/Gateway/Gateway.Application/Interfaces/IUserRepository.cs` | Sửa | `UnlockUser` |
| `Base/Gateway/Gateway.Infrastructure/Repositories/UserRepository.cs` | Sửa | Mở khoá, lọc SiteId |
| `Base/Gateway/Gateway.Api/Controllers/UserController.cs` | Sửa | Action unlock |
| `Base/Gateway/Gateway.Infrastructure/DependencyInjection.cs` | Sửa | Bind options |
| `Base/Gateway/Gateway.Api/appsettings.json` | Sửa | `LoginLockout`: 5 lần, 15 phút |
| `CommonLibs/Options/LoginLockoutOptions.cs` | Tạo | Ngưỡng, thời gian |
| `Base/Gateway/Gateway.Application/Features/User/UnlockUser/{UnlockUserCommand,UnlockUserCommandHandler}.cs` | Tạo | Command |
| `Base/Gateway/Gateway.Api/SQL/N8_2_user_lockout.sql` | Tạo | Cột mới, seed Function `UnlockUser` |

## 4. Thay đổi cơ sở dữ liệu
`tbl_Users`: `FailedLoginCount INT NOT NULL DEFAULT 0`, `LockoutEndDate DATETIME2 NULL`. Seed Function `UnlockUser` (đủ Module/Screen vì có FK).

## 5. API / giao diện
| Phương thức | Đường dẫn | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| POST | `/api/authorization/login` | như cũ | như cũ | 401 sai thông tin hoặc không active (cùng thông báo); 423 đang khoá |
| POST | `/api/user/{userId}/unlock` `[RequireFunction("UnlockUser")]` | route | `Response<bool>` | 404 không thuộc Site |

## 6. Tên theo convention
`LoginLockoutOptions`, `UnlockUserCommand`, mã lỗi `[Authorization_Repo_Login-NN]`, `[User_Repo_UnlockUser-NN]`.

## 7. Luồng xử lý
Tra user → đang khoá thì 423 → `Status != 1` thì 401 → sai mật khẩu: tăng đếm bằng **một câu `UPDATE` nguyên tử**, đạt ngưỡng thì đặt `LockoutEndDate` → đúng: đặt đếm về 0. Lưu ý `UpdateUser` mặc định `Status = 1` khi không gửi: không được vô tình mở lại user đã khoá.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Lần sai thứ 5 khoá; mật khẩu đúng ngay sau đó trả 423 | Unit/Tay |
| AC2 | Sau 15 phút đăng nhập đúng được, đếm về 0 | Unit/Tay |
| AC3 | User `Status` 0 hoặc -1 nhận 401 giống sai mật khẩu | Unit/Tay |
| AC4 | UserId không tồn tại nhận đúng thông báo như sai mật khẩu | Unit |
| AC5 | Admin mở khoá thì đăng nhập được ngay; không mở được user Site khác | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
