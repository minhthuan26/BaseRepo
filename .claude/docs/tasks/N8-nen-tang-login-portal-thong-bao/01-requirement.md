# N8 — Nền tảng cho module nghiệp vụ: Đăng nhập chung, Portal module, Thông báo realtime · Phân tích yêu cầu

- **Người viết:** BA (skill `ba-requirements`) · **Ngày:** 2026-12-13 · **Module:** 1 (Gateway), 2 (Site), 5 (CommonLibs), service mới `Base/Notification`
- **Trạng thái:** ✅ người dùng chốt yêu cầu ngày 2026-12-13

## 1. Bối cảnh và mục tiêu
Các module nghiệp vụ sắp tới (Ngân hàng máu, Kho máu, Booking...) cần một nền dùng chung trong `Base/`:
đăng nhập một lần, một portal chỉ hiện module user được dùng, và một kênh đẩy thông báo/sự kiện realtime.

Thành công khi: user đăng nhập một lần ở portal, thấy đúng các module được phân quyền, mở được module
(nhúng hoặc host riêng) mà không phải đăng nhập lại, và nhận được thông báo do module gửi.

## 2. Yêu cầu gốc
> ở project Base mình muốn thêm 1 số module để làm nền cho các model khác:
> 1. Login: có thể dùng lại Gateway hoặc viết riêng, đây sẽ là nơi đăng nhập cho các module khác sử dụng tài khoản mật khẩu hoặc sso
> 2. Socket: Quản lý thông báo, đẩy sự kiện realtime, signalr, quản lí các channel
> 3. Màn hình chung để quản lí các module sau đăng nhập, ví dụ: user được phân quyền cho module Ngân hàng máu, kho máu thì chỉ thấy và được quyền truy cập các module đó, đồng thời các module đó có thể chạy thông qua module Base này theo dạng build micro FE, remote endtry hoặc link host riêng có liên kết

### Đã chốt qua trao đổi
- "SSO" = **một lần đăng nhập nội bộ**; không có IdP ngoài, không làm OIDC provider. Auth **giữ trong Gateway**.
- Repo này **chỉ làm backend**; portal shell và module FE ở repo khác.
- User thấy module khi **Site được bật module** và user có **ít nhất 1 Function** trong module.
- Module host riêng nằm **cùng domain gốc** (cùng domain hoặc subdomain).
- Một tài khoản chỉ có **1 phiên**; đăng nhập mới đá phiên cũ.
- Sai mật khẩu **5 lần → khoá 15 phút**, Admin mở sớm được.
- Vá: user đã xoá/khoá không đăng nhập và không gia hạn được.
- Thông báo gửi tới **user, Role/Site, module, channel tự tạo**; **lưu** và có đã đọc/chưa đọc.
- Module gửi bằng **RabbitMQ hoặc REST**. Socket chạy **1 instance**.
- Thứ tự: **Login → Portal → Socket**.

## 3. Hiện trạng
| Phần | Đã có | Thiếu |
|---|---|---|
| Đăng nhập | `AuthorizationController` (login, logout, renew-token), JWT HMAC-SHA512, access 1h, refresh 7 ngày lưu ở `tbl_Users.RefreshToken`; mỗi service tự verify qua `CommonLibs/Middlewares/AuthorizationMiddleware.cs` | Không lọc `Status` khi login; không khoá khi sai nhiều lần; access token cũ vẫn dùng được sau logout; renew chỉ chạy khi access token đã hết hạn |
| Phân quyền module | `tbl_Modules`, `tbl_Site_Module`, `tbl_Screens`, `tbl_Functions`, `tbl_Role_Function`, `tbl_User_Role`; `GET /api/site/site-module/my` (module của Site, không lọc theo user) | API module theo quyền user; URL, `remoteEntry`, icon, thứ tự, loại host |
| Realtime | RabbitMQ publish/subscribe theo queue (`CommonLibs/Services/RabbitMQService.cs`), Redis cache | SignalR, Hub, bảng và API thông báo, channel |

## 4. Luồng nghiệp vụ

### 4.1 Đăng nhập (phần Login)
1. User gửi UserId, Password, SiteId tới Gateway.
2. Hệ thống kiểm tra khoá tạm → `Status` → mật khẩu.
3. Đúng: xoá bộ đếm sai, tạo phiên mới (mã phiên `sid` nằm trong JWT), vô hiệu phiên cũ, trả access token và cookie refresh.
4. Mọi request ở cả 4 service (và hub) kiểm tra `sid` còn là phiên hiện hành.
5. Module host riêng gọi Gateway kèm cookie refresh để lấy access token, không cần đăng nhập lại.
6. Logout: phiên bị huỷ, access token của phiên đó bị từ chối ngay.

### 4.2 Portal (phần Portal)
1. Quản trị khai báo thông tin hiển thị cho module: loại host (`RemoteEntry` | `ExternalLink`), URL, `remoteEntry`, tên remote, exposed module, route, icon, thứ tự, mô tả.
2. Sau đăng nhập, portal gọi API "module của tôi".
3. API trả module đang bật cho Site và user có ≥1 Function, sắp theo thứ tự, kèm Screen và FunctionId user được dùng.
4. FE dựng menu và nạp module. API của module vẫn tự kiểm quyền.

### 4.3 Thông báo realtime (phần Socket)
1. FE kết nối hub qua Gateway bằng access token; hệ thống tự đưa kết nối vào nhóm user, Site, Role, module.
2. Module nghiệp vụ gửi thông báo qua RabbitMQ hoặc REST, chỉ rõ Site và đối tượng nhận.
3. Loại **thông báo**: lưu DB, đẩy tới người đang online; người offline thấy khi mở lại.
4. Loại **sự kiện** (ví dụ "làm mới danh sách kho"): chỉ đẩy, không lưu.
5. User xem danh sách, số chưa đọc, đánh dấu đã đọc (một hoặc tất cả).
6. Admin tạo/sửa/xoá channel và thành viên; module có thể đăng ký channel qua API.

## 5. Quy tắc nghiệp vụ

### Đăng nhập
- R1: Chỉ user `Status = 1` được đăng nhập, gia hạn token.
- R2: Sai 5 lần liên tiếp thì khoá 15 phút; ngưỡng và thời gian khoá cấu hình được. Đăng nhập đúng đặt lại bộ đếm.
- R3: Đang khoá thì từ chối kể cả khi mật khẩu đúng.
- R4: Mỗi tài khoản (theo Site) có đúng 1 phiên. Phiên mới chỉ sinh ra khi gọi login; lấy access token bằng cookie không tạo phiên mới.
- R5: Gia hạn token nạp lại Role và Function từ DB, không sao chép claim cũ.
- R6: Danh sách origin được CORS và cờ `Secure` của cookie đọc từ cấu hình, không viết cứng.
- R7: Xoá/khoá user hoặc Admin đổi mật khẩu cho user thì phiên của user đó bị huỷ.

### Portal
- R8: Hiện module khi: module `Status = 1`, `tbl_Site_Module` đang bật và user có ≥1 Function active thuộc Screen active của module.
- R9: Role `Admin` của Site theo cùng quy tắc R8, không được ưu tiên.
- R9a: Thông tin hiển thị module dùng chung mọi Site (lưu ở `tbl_Modules`), chỉ tài khoản quản trị hệ thống khai trong cấu hình được sửa.
- R9b: Site tắt module thì Function của module đó không được nạp vào quyền của user (login, gia hạn, nạp lại cache); bật/tắt xoá cache quyền của user trong Site. Chỉ chặn được action có `[RequireFunction]`.
- R10: URL và `remoteEntry` phải thuộc danh sách domain cho phép trong cấu hình, giao thức `http`/`https`.
- R11: Ẩn module trên portal không thay cho kiểm quyền ở API.

### Gateway và gọi nội bộ (bổ sung 2026-12-13)
- R18: Mọi route Gateway và mọi action ở service mặc định bắt đăng nhập. Ngoại lệ ẩn danh khai trong code (`[AllowAnonymous]`, danh sách trắng route ở Gateway); sửa appsettings không nới lỏng được.
- R19: API nội bộ nằm dưới `/internal/...`, đòi khoá nội bộ từ biến môi trường; Gateway không chuyển tiếp tiền tố này từ client.
- R20: URL nội bộ của service tìm theo thứ tự Redis `Local_Url:{ApplicationId}` → cột `tbl_Modules.InternalUrl` → cấu hình `InternalServices`; nhớ trong bộ nhớ 30 giây; host phải thuộc danh sách cho phép.
- R21: `InternalUrl` chỉ quản trị hệ thống sửa được, không trả về FE.
- R22: Service không có bảng user (AdministrativeUnit, Booking) hỏi phiên và quyền qua API nội bộ của Gateway, không đọc DB `BaseRepo`.
- R23: Trong một phiên, refresh token không đổi; hết hạn sau 7 ngày thì đăng nhập lại.
- R24: Có API để Admin đặt lại mật khẩu cho user cùng Site; đặt lại thì phiên của user đó bị huỷ.
- R25: Service thông báo dùng chung DB `BaseRepo`.

### Thông báo
- R12: Mọi thông báo và channel thuộc đúng 1 Site; không gửi chéo Site.
- R13: Người nhận được xác định **tại thời điểm gửi**; user được cấp quyền sau đó không thấy thông báo cũ.
- R14: User chỉ đọc và đánh dấu thông báo của chính mình.
- R15: Gửi qua REST cần khoá API gắn với hệ thống gửi, hoặc user có Function `SendNotification`.
- R16: Thông điệp RabbitMQ có mã định danh; nhận lại cùng mã thì bỏ qua.
- R17: Phiên bị huỷ thì kết nối hub của phiên đó bị ngắt trong tối đa 60 giây.

## 6. Trường hợp biên và lỗi
| Tình huống | Hành vi mong đợi |
|---|---|
| UserId không tồn tại | Cùng thông báo lỗi như sai mật khẩu (401), không lộ tài khoản có tồn tại |
| Hai lần login đồng thời | Chỉ phiên ghi sau cùng còn hiệu lực |
| Request dùng token của phiên cũ | 401, mã lỗi riêng để FE biết "đã đăng nhập ở nơi khác" |
| Redis không truy cập được hoặc không có cache | Gateway, Site đối chiếu DB; AdministrativeUnit, Booking hỏi API nội bộ của Gateway; Gateway cũng không tới được thì trả 503 |
| Module chưa khai URL/`remoteEntry` | Không trả trong "module của tôi" |
| User không có quyền module nào | Danh sách rỗng, không lỗi |
| Gửi tới đối tượng không có ai | Thành công, số người nhận = 0 |
| RabbitMQ nhận thông điệp sai định dạng | Ghi log, loại khỏi queue, không lặp vô hạn |
| RabbitMQ hoặc service Socket dừng | Đăng nhập và module nghiệp vụ vẫn chạy; thông điệp chờ trong queue durable |
| FE mất kết nối hub | Kết nối lại, lấy thông báo lỡ bằng API danh sách |

## 7. Dữ liệu và bảo mật
- Không log mật khẩu, token, khoá API. Phải che `access_token` trên query string (SignalR dùng query) ở log Serilog, log4net và `GlobalExceptionMiddleware`.
- `remoteEntry` là mã JavaScript được portal nạp và chạy, nên quyền sửa thông tin hiển thị module phải chặt (Q2).
- Nội dung thông báo không được chứa dữ liệu y tế/định danh của người hiến; module gửi chịu trách nhiệm, service không ghi nội dung vào log.
- `SiteId` của request người dùng lấy từ claim `site_id`.
- Ghi log sự kiện khoá tài khoản, mở khoá, phiên bị đá (không kèm token).

## 8. Phụ thuộc
- Nên chạy **N7-1** (migration tự động) trước, để thay đổi DB viết thành migration. N7 chưa xong thì viết script SQL mới trong `SQL/` của service.
- 🔑 SQL Server + Redis + RabbitMQ để verify runtime (máy dev hiện chưa có SQL Server/Redis).
- M1 (xUnit) chưa có; unit test cho N8 cần M1, nếu không thì verify tay.
- Liên quan M12 (auth chưa verify runtime).
- Ảnh hưởng FE: renew-token đổi hành vi, login có thể trả lỗi khoá và lỗi "phiên bị thay thế".

## Ngoài phạm vi
- Đăng nhập Google/Microsoft/AD-LDAP, OIDC provider, service Identity riêng.
- Code FE; module nghiệp vụ Ngân hàng máu/Kho máu (M21).
- Email, SMS, push mobile; chat giữa người dùng; nhiều instance Socket (Redis backplane); tự xoá thông báo cũ.
- Đổi cách lưu mật khẩu sang hash.
- Xoá thông tin đăng nhập DB đang log ở `CommonLibs/Utils/SqlConnectionFactory.cs:88` (không được chọn đợt này).
- Sửa UQ thiếu `SiteId` ở `tbl_User_Role`, `tbl_Role_Function`.

## 9. Câu hỏi còn mở
Q1–Q4 và ba đề xuất (lấy access token bằng cookie, Admin thấy mọi module đang bật, giới hạn domain cho URL/`remoteEntry`):
người dùng **chốt theo đề xuất** ngày 2026-12-13. Q5–Q7 cũng chốt theo đề xuất cùng ngày (Q7 thay đề xuất "Admin thấy mọi module").

- [x] **Q5.** Thông tin hiển thị module (URL, `remoteEntry`, icon, thứ tự) dùng chung mọi Site hay mỗi Site khai riêng? Đề xuất: dùng chung, lưu ở `tbl_Modules`.
- [x] **Q6.** Site tắt module thì có chặn luôn API của module đó không? Hiện login nạp Function không xét `tbl_Site_Module`, nên tắt module chỉ ẩn được trên portal. Đề xuất: chặn, bằng cách không nạp Function của module đang tắt và xoá cache quyền của user trong Site khi bật/tắt. Giới hạn: chỉ chặn được action có `[RequireFunction]`, không chặn action đọc.
- [x] **Q7.** Xem lại R9. `AuthorizationMiddleware.cs:183-186` đã bỏ việc Admin bỏ qua kiểm tra Function, nên nếu portal hiện mọi module cho Admin thì Admin có thể mở module rồi bị 403. Đề xuất: bỏ R9, Admin theo cùng quy tắc R8.

### Đã chốt theo đề xuất
R22 thay phần "trả 503" của Q1.

- [x] **Q1.** Redis không truy cập được khi kiểm tra phiên. Đề xuất: Gateway đối chiếu DB; service không có bảng user (AdministrativeUnit, Booking) từ chối request (503). Đổi lại: Redis chết thì hai service đó ngừng phục vụ request cần đăng nhập.
- [x] **Q2.** Ai được sửa thông tin hiển thị module? Catalog `tbl_Modules` dùng chung mọi Site, nên Admin của một Site sửa là ảnh hưởng tất cả. Đề xuất: khai trong cấu hình danh sách tài khoản quản trị hệ thống, chỉ họ được sửa.
- [x] **Q3.** Khoá API cho hệ thống gửi qua REST. Đề xuất: khai trong biến môi trường, mỗi khoá gắn 1 Site; chưa làm màn hình quản lý khoá.
- [x] **Q4.** "Module của tôi" trả đến mức nào? Đề xuất: Module + Screen + FunctionId.
