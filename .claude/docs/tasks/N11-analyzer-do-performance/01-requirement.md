# N11 — Analyzer: đo performance API và báo cáo · Phân tích yêu cầu

- **Người viết:** BA (skill `ba-requirements`) · **Ngày:** 2026-12-13 · **Module:** 5 (CommonLibs / hạ tầng) + service mới `Base/Analyzer`
- **Trạng thái:** ✅ người dùng chốt yêu cầu ngày 2026-12-13

## 1. Bối cảnh và mục tiêu
Hệ thống chưa có nơi nào cho biết API nào chậm, API nào lỗi nhiều, Site nào dùng nhiều. Cần một service gom số liệu
từ mọi service và trả báo cáo qua API cho portal (FE ở repo khác).

Người dùng báo cáo: **quản trị hệ thống** (toàn bộ) và **Admin Site** (chỉ Site mình).

Thành công khi: gọi một API bất kỳ, sau tối đa 1 phút (Elasticsearch và Filebeat đang chạy) request đó xuất hiện
trong số liệu của đúng service, đúng API, đúng Site.

## 2. Yêu cầu gốc
> mình cần thêm 1 module Analyzer với mục đích dùng để đo performance của hệ thống, api và đưa ra các báo cáo, có thể
> sinh 1 module statistic riêng hoặc làm chung

Đã chốt khi trao đổi: chỉ đo API; một service `Analyzer` chung (báo cáo nằm bên trong); lưu/tổng hợp bằng
Elasticsearch, Kibana để tra cứu chi tiết; API cho web; chạy nhiều máy; giữ 30 ngày.

Bổ sung 2026-12-13 (nguyên văn): "đồng ý đề xuất, nhưng mình cũng muốn ghi lại số liệu thống kê vào sql server vì
elastic chỉ lưu 30 ngày, tuần xuất ghi có thể là 1 tuần 1 lần hoặc 3 ngày 1 lần hoặc thủ côgn" (hiểu là: **chu kỳ**
ghi số liệu tổng hợp vào SQL Server là 7 ngày, 3 ngày, hoặc chạy tay).

## 3. Hiện trạng
Đã đọc code:
- `CommonLibs/Logging/SerilogExtension.cs`: log chi tiết method, path, query, status, header, body (không có thời gian
  xử lý); dòng tóm tắt `UseSerilogRequestLogging` có `Elapsed` (ms) và `CorrelationId`.
- Cả 4 service bật `LogRequestBody` và `LogResponseBody`. Header được che, **body và query string không được che**:
  theo code, mật khẩu đăng nhập/đổi mật khẩu và token đang được ghi nguyên văn (chưa mở file log để xác nhận).

Theo khảo sát của subagent (chưa tự kiểm lại):
- Không có route template, userId, siteId trong log; không có health check, metrics.
- Gateway tạo `X-Correlation-ID` nhưng không chuyển xuống service.
- Mỗi service ghi file JSON `Logs/{service}_log-.json`. `Elastic/` có Elasticsearch/Kibana/Filebeat 9.4.2; đường dẫn
  input của Filebeat đã cũ, thiếu Booking. Thư mục `Elastic` nằm trong `.gitignore`.
- `GlobalExceptionMiddleware` cũng log body thô; `Log4netExtension.cs` là đường log thứ hai (hiện không dùng).

## 4. Luồng nghiệp vụ
1. Client gọi API (qua Gateway hoặc gọi nội bộ giữa service).
2. Mỗi service xử lý request ghi **đúng một** dòng số liệu vào file log: thời điểm, service, method, route template,
   status, thời gian xử lý (ms), siteId, userId, correlationId.
3. Filebeat trên từng máy service gửi file log về Elasticsearch.
4. Người dùng gọi API báo cáo của `Analyzer`; `Analyzer` kiểm quyền, truy vấn Elasticsearch, trả `Response<T>`.
5. Đội kỹ thuật tra cứu chi tiết trực tiếp trên Kibana.
6. Theo chu kỳ cấu hình, hoặc khi quản trị hệ thống bấm chạy tay, `Analyzer` tổng hợp số liệu theo ngày từ
   Elasticsearch và ghi vào SQL Server.

## 5. Quy tắc nghiệp vụ

### Che dữ liệu trong log (task đầu tiên, làm trước, không chờ N8)
- R1: Giá trị của trường có tên chứa `password`, `token`, `secret`, `authorization`, `apikey`, `connectionstring`,
  `otp` (không phân biệt hoa thường, kể cả JSON lồng nhau, form, query string) được ghi là `***`.
- R2: API đăng nhập, đổi mật khẩu, đặt lại mật khẩu, renew token: không ghi body request và response.
- R3: Che **trước** khi cắt độ dài. Body không phân tích được thì không ghi nội dung, chỉ ghi "không ghi".
- R4: Áp cho `SerilogExtension`, `Log4netExtension` và `GlobalExceptionMiddleware`.

### Thu số liệu
- R5: `siteId`, `userId` chỉ lấy từ claim đã xác thực, không lấy từ header hay input client. Request anonymous để trống.
- R6: Route template lấy từ endpoint đã khớp (VD `api/role/{roleId}`). Request không khớp route nào gộp vào
  `unmatched`.
- R7: Gateway chuyển `X-Correlation-ID` xuống service (tạo mới nếu client không gửi).
- R8: Không tính request tới swagger, health check.
- R9: Thu số liệu lỗi không được làm request nghiệp vụ lỗi hoặc dừng service.

### Báo cáo
- R10: **Lỗi** = status ≥ 500. 4xx đếm thành cột riêng, không tính vào tỉ lệ lỗi.
- R11: Số liệu tách theo service, **không cộng dồn** giữa Gateway và service sau. Tổng toàn hệ thống lấy theo Gateway.
  Báo cáo theo từng API lấy từ service xử lý; lỗi phát sinh tại Gateway (401, 403, 502...) nằm ở số liệu Gateway.
- R12: **Tổng quan**: theo service trong khoảng thời gian: số request, trung bình, p95, số 4xx, số 5xx, tỉ lệ lỗi.
- R13: **Top API**: xếp theo p95 hoặc theo số lỗi; mặc định 10, tối đa 100.
- R14: **Xu hướng 1 API**: theo giờ hoặc ngày; kèm tối đa 50 request lỗi gần nhất (thời điểm, status, thời gian,
  correlationId, siteId, userId; **không** kèm body, header).
- R15: **Theo Site/user**: số request, số lỗi theo Site và theo user.
- R16: Khoảng thời gian mặc định 24 giờ, tối đa 366 ngày. Thời gian nhận và trả theo ISO-8601 có múi giờ.
  Khoảng nằm trọn trong 30 ngày gần nhất đọc từ Elasticsearch (xem được theo giờ). Khoảng dài hơn hoặc cũ hơn
  trả theo **ngày**: ngày đã ghi lấy từ SQL, ngày chưa ghi lấy từ Elasticsearch.

### Quyền và lưu trữ
- R17: Quản trị hệ thống (cấu hình `SystemAdmins` của N8-6) xem toàn bộ.
- R18: Admin Site (claim `admin_site`) xem cả 4 báo cáo nhưng luôn bị lọc theo Site của mình; tham số Site khác bị bỏ
  qua. Request không có siteId không hiện với Admin Site.
- R19: Người dùng còn lại nhận 403.
- R20: Dữ liệu trong Elasticsearch giữ 30 ngày, cũ hơn bị xoá tự động.

### Lưu thống kê vào SQL Server
- R21: Chu kỳ tự động cấu hình bằng số ngày: mặc định 7, nhận 1 đến 14 (VD 3), `0` = tắt, chỉ chạy tay.
  Giờ chạy cấu hình được, mặc định 01:00.
- R22: Quản trị hệ thống chạy tay được bất cứ lúc nào, cho một khoảng ngày còn trong 30 ngày. Admin Site không chạy
  được.
- R23: Chỉ ghi ngày **đã kết thúc**. "Ngày" tính theo múi giờ cấu hình, mặc định UTC+7.
- R24: Mỗi lần chạy tự động xử lý mọi ngày chưa ghi kể từ lần thành công trước (tự bù khi service từng tắt), trong
  phạm vi 30 ngày. Ngày đã quá 30 ngày mà chưa ghi thì ghi nhận là "mất dữ liệu" trong lịch sử chạy.
- R25: Chạy lại một ngày thì **thay thế** số liệu ngày đó, không nhân đôi. Nếu Elasticsearch không còn dữ liệu của
  ngày đó thì **giữ nguyên** số đã ghi, không ghi đè bằng 0.
- R26: Đang có một lần chạy thì yêu cầu chạy tiếp bị từ chối (409).
- R27: Lưu lịch sử chạy: thời điểm, tự động/tay, người chạy, khoảng ngày, kết quả, số dòng, lỗi.
- R28: Số liệu lưu theo ngày, gồm 2 nhóm:
  - theo API: ngày, service, method, route template, siteId: số request, tổng thời gian, lớn nhất, p50, p95, số 4xx,
    số 5xx;
  - theo user: ngày, siteId, userId: số request, số 4xx, số 5xx.
  Không lưu từng request.
- R29: Trung bình nhiều ngày tính từ tổng thời gian / số request (chính xác). p95 **không gộp được** giữa các ngày:
  xu hướng hiện p95 từng ngày; tổng quan và top API trên khoảng dài hiện "p95 ngày cao nhất".
- R30: Số liệu trong SQL giữ vô thời hạn, chưa làm tự xoá.

## 6. Trường hợp biên và lỗi
| Tình huống | Hành vi mong đợi |
|---|---|
| Elasticsearch không kết nối được | API báo cáo trả 503 có mã lỗi; service nghiệp vụ vẫn chạy bình thường |
| Filebeat dừng rồi chạy lại | Gửi tiếp phần log còn trong file, không mất và không nhân đôi trong phạm vi file còn giữ |
| Không có dữ liệu trong khoảng thời gian | 200, danh sách rỗng, các số bằng 0 |
| Khoảng thời gian > 366 ngày, `from` > `to`, top > 100 | 400 |
| SQL Server của `Analyzer` không kết nối được | Lần ghi báo lỗi và chạy lại ở chu kỳ sau; báo cáo trong 30 ngày vẫn chạy |
| Chạy tay cho khoảng cũ hơn 30 ngày hoặc ngày hôm nay | 400 |
| Ghi dở thì lỗi | Ngày đó không lưu một phần; lần sau ghi lại |
| Báo cáo dài hỏi theo giờ | 400, chỉ hỗ trợ theo ngày |
| Admin Site hỏi một API mà Site mình chưa gọi | Kết quả rỗng |
| Service đích chết | Request 502 nằm ở số liệu Gateway |
| Đồng hồ các máy lệch | Dùng thời điểm do service ghi; yêu cầu đồng bộ giờ (ghi trong hướng dẫn triển khai) |

## 7. Dữ liệu và bảo mật
- Số liệu gồm userId, siteId; không gồm body, header, query string.
- DB `Analyzer` riêng; chuỗi kết nối để ở cấu hình như các service khác, không hardcode. SQL giữ userId lâu hơn 30
  ngày, áp cùng quyền xem R17–R19.
- Log chi tiết vẫn còn body đã che, **tên, SĐT, email vẫn có thể xuất hiện**. Ai vào được Kibana sẽ đọc được, nên
  Kibana chỉ cho đội kỹ thuật.
- Tài khoản Elasticsearch đọc từ biến môi trường; `Analyzer` dùng tài khoản chỉ đọc, Filebeat dùng tài khoản chỉ ghi.
- Nhiều máy: kết nối Filebeat → Elasticsearch và `Analyzer` → Elasticsearch phải dùng TLS.
- Log **đã ghi trước khi vá** có thể chứa mật khẩu. Việc xoá file log/index cũ và đổi mật khẩu các tài khoản liên quan
  do người vận hành quyết định và thực hiện; task không tự xoá.

## 8. Phụ thuộc
- Thứ tự đã chốt: **task che log → N8 → phần còn lại của N11**.
- Cần N8-1 (bảo vệ Gateway, mặc định chặn) và N8-6 (`SystemAdmins`, `IsSystemAdmin()`).
- 🔑 Elasticsearch chạy được (dev hoặc server), chứng chỉ TLS và tài khoản, để verify.
- Không thêm package: gọi Elasticsearch bằng `HttpClient` qua REST; SQL qua Dapper như các service khác; lịch chạy
  bằng `BackgroundService`.
- 🔑 SQL Server cho DB `Analyzer`; script trong `Analyzer.Api/SQL/`, dùng cơ chế migration N7 nếu đã làm xong.
- `Analyzer` chạy 1 instance.
- Cấu hình Filebeat mẫu phải nằm trong repo (thư mục của `Analyzer`), vì `Elastic` không được git theo dõi.

## Ngoài phạm vi
Đo SQL chậm; CPU/RAM/đĩa; up/down và heartbeat; cảnh báo ngưỡng; xuất file Excel/CSV; đổi chu kỳ ghi qua API (chỉ qua cấu hình); tự xoá số liệu SQL; màn hình SystemManagement; thống kê
nghiệp vụ (M20); OpenTelemetry/Prometheus.

## 9. Câu hỏi còn mở
Không có câu hỏi chặn. R2, R10, R11, R18 và "không thêm package" đã được người dùng đồng ý ngày 2026-12-13.
Các điểm BA đề xuất thêm cho phần SQL, chốt cùng yêu cầu: lưu theo ngày (R28), p95 ngày cao nhất (R29), giữ vô thời
hạn (R30).
