# N8-5 — Đăng nhập chung cho module host riêng (renew bằng cookie, CORS) · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R5, R6, R23 · **Phụ thuộc:** N8-3

## 1. Phạm vi
`renew-token` chỉ cần cookie refresh, dựng claim mới từ DB, không đổi refresh token; CORS và cờ `Secure` từ cấu hình.

## 2. Ngoài phạm vi
- Module khác domain gốc, mã đổi token một lần, cấu hình HTTPS/hạ tầng.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| `renew-token` | FE hiện tại: không cần gửi access token cũ; body không còn `RefreshToken` | Báo FE (breaking) |
| CORS | Site, Booking đang cho mọi origin | Sẽ chỉ còn origin khai trong cấu hình |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Gateway/Gateway.Infrastructure/Repositories/AuthorizationRepository.cs` | Sửa | Tìm user theo refresh token, kiểm Status, nạp Role/Function, giữ `sid` |
| `Base/Gateway/Gateway.Api/Controllers/AuthorizationController.cs` | Sửa | Cờ `Secure` từ cấu hình |
| `Base/Gateway/Gateway.Contract/DTOs/AuthorizationDTO.cs` | Sửa | Không trả `RefreshToken` trong body |
| `CommonLibs/Options/{AllowedOriginOptions,AuthCookieOptions}.cs` | Tạo | Origin, `Secure` |
| `Base/{Gateway,Site,AdministrativeUnit}/*.Api/Program.cs`, `SportsBooking/Booking/Booking.Api/Program.cs` | Sửa | CORS từ cấu hình |
| `Base/{Gateway,Site,AdministrativeUnit}/*.Api/appsettings.json`, `SportsBooking/Booking/Booking.Api/appsettings.json` | Sửa | `AllowedOrigins`; Gateway thêm `AuthCookie:Secure` |

## 4. Thay đổi cơ sở dữ liệu
Không.

## 5. API / giao diện
| Phương thức | Đường dẫn | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| POST | `/api/authorization/renew-token` | cookie `RefreshToken`, header thiết bị | access token mới | 401 cookie sai/hết hạn/phiên bị thay; user không active |

## 6. Tên theo convention
`AllowedOriginOptions`, `AuthCookieOptions`, mã lỗi `[Authorization_Repo_RenewToken-NN]`.

## 7. Luồng xử lý
Module FE (`POST`, `credentials: include`) → Gateway đọc cookie → tra user → claim mới → trả access token. `SameSite=Strict` giữ nguyên (chỉ chạy khi subdomain cùng domain gốc và cùng scheme). `Secure` mặc định `false` cho dev, bật `true` khi có HTTPS.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Chỉ có cookie (không có access token) lấy được access token | Tay |
| AC2 | 2 request renew đồng thời cùng thành công | Tay |
| AC3 | Đổi Role rồi renew: claim phản ánh Role mới | Unit/Tay |
| AC4 | Đăng nhập nơi khác rồi renew bằng cookie cũ: 401 | Tay |
| AC5 | Origin ngoài cấu hình không nhận header CORS | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
