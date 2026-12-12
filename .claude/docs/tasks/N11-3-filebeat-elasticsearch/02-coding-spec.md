# N11-3 — Filebeat và Elasticsearch (cấu hình mẫu, giữ 30 ngày) · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R20, mục 7, 8 · **Phụ thuộc:** N11-2 · 🔑 Elasticsearch để verify

## 1. Phạm vi
Cấu hình mẫu và hướng dẫn triển khai nhiều máy: gửi log và số liệu lên Elasticsearch, index template, tự xoá sau 30 ngày, tài khoản tách quyền.

## 2. Ngoài phạm vi
- Sửa thư mục `Elastic/` (không được git theo dõi; người vận hành tự chép cấu hình mẫu vào).
- Dashboard Kibana dựng sẵn, cài đặt chứng chỉ TLS thay người vận hành.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
Chỉ thêm file cấu hình và tài liệu, không đổi code.

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Analyzer/deploy/filebeat.example.yml` | Tạo | Input `filestream` cho log và metrics của mọi service (kể cả Booking), đường dẫn và địa chỉ là placeholder, TLS, mật khẩu từ biến môi trường/keystore |
| `Base/Analyzer/deploy/es-index-template.json` | Tạo | Mapping `apimetrics-*`: `Service`, `Method`, `Route`, `SiteId`, `UserId`, `CorrelationId` kiểu `keyword`; `ElapsedMs` `float`; `StatusCode` `short`; `IsProxied` `boolean`; `@timestamp` `date` |
| `Base/Analyzer/deploy/es-ilm-policy.json` | Tạo | Xoá index sau 30 ngày (cả `apimetrics-*` và `log-*`) |
| `Base/Analyzer/deploy/es-roles.json` | Tạo | Role chỉ ghi (Filebeat), role chỉ đọc `apimetrics-*` (Analyzer) |
| `Base/Analyzer/deploy/README.md` | Tạo | Các bước cài, đồng bộ giờ, cách kiểm tra |

## 4. Thay đổi cơ sở dữ liệu
Không.

## 5. API / giao diện
Index: `apimetrics-yyyy.MM.dd`, `log-{service}-yyyy.MM.dd`.

## 6. Tên theo convention
Không có class mới.

## 7. Luồng xử lý
File JSON → Filebeat đổi `@t` thành `@timestamp`, tạo `_id` bằng `fingerprint` (chống nhân đôi khi gửi lại) → Elasticsearch qua TLS → ILM xoá sau 30 ngày.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Gọi 1 API, trong 1 phút có đúng 1 document trong `apimetrics-*` | Tay 🔑 |
| AC2 | Dừng Filebeat, gọi API, bật lại: document xuất hiện đủ, không trùng | Tay 🔑 |
| AC3 | Tài khoản của Analyzer không ghi/xoá được; tài khoản Filebeat không đọc được | Tay 🔑 |
| AC4 | ILM gắn vào index mới với tuổi xoá 30 ngày | Tay 🔑 |
| AC5 | File mẫu không chứa mật khẩu, khoá, địa chỉ thật | Review |

## 9. Lệnh kiểm tra
- `filebeat test config -c filebeat.yml` · `filebeat test output`
