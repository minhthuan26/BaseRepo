# N11-5 — Top API, xu hướng một API, theo Site/user · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R13–R16, R18 · **Phụ thuộc:** N11-4

## 1. Phạm vi
Ba API báo cáo còn lại, đọc từ Elasticsearch trong 30 ngày gần nhất.

## 2. Ngoài phạm vi
- Khoảng quá 30 ngày (N11-7), xuất file.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
Chỉ thêm trong service `Analyzer`.

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Analyzer/Analyzer.Api/Controllers/ReportController.cs` | Sửa | 3 action |
| `Base/Analyzer/Analyzer.Contract/DTOs/ReportDTO.cs` | Sửa | Filter/Output mới |
| `Base/Analyzer/Analyzer.Application/Interfaces/IReportRepository.cs` | Sửa | 3 method |
| `Base/Analyzer/Analyzer.Application/Features/Report/{GetTopApis,GetApiTrend,GetUsage}/*` | Tạo | Query + handler |
| `Base/Analyzer/Analyzer.Infrastructure/Repositories/ReportRepository.cs` | Sửa | Aggregation |

## 4. Thay đổi cơ sở dữ liệu
Không.

## 5. API / giao diện
| Phương thức | Đường dẫn (qua Gateway) | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| GET | `/api/analyzer/report/top-api` | `from`, `to`, `service?`, `sortBy` = `p95`\|`error`, `top` (10, tối đa 100), `siteId?` | Danh sách `service`, `method`, `route`, `requestCount`, `avgMs`, `p95Ms`, `count4xx`, `count5xx` | 400, 403, 503 |
| GET | `/api/analyzer/report/api-trend` | `from`, `to`, `service`, `method`, `route`, `interval` = `hour`\|`day`, `siteId?` | `points[]` và `recentErrors[]` (tối đa 50: thời điểm, status, `elapsedMs`, `correlationId`, `siteId`, `userId`) | 400, 403, 503 |
| GET | `/api/analyzer/report/usage` | `from`, `to`, `groupBy` = `site`\|`user`, `top`, `siteId?` | Danh sách `siteId`, `userId?`, `requestCount`, `count4xx`, `count5xx` | 400, 403, 503 |

## 6. Tên theo convention
`GetTopApisQuery`, `GetApiTrendQuery`, `GetUsageQuery`, mã lỗi `[Report_Repo_{Method}-NN]`.

## 7. Luồng xử lý
Phạm vi Site dùng chung cách của N11-4. Gộp theo `(Service, Method, Route)`; `usage` theo user gộp theo `(SiteId, UserId)` vì `UserId` chỉ duy nhất trong một Site. `top-api`, `api-trend` và `usage` bỏ các dòng `IsProxied = true` để không đếm hai lần; API Gateway tự xử lý vẫn được tính. Riêng khi chọn `service` là Gateway thì `top-api` gồm cả dòng chuyển tiếp. Giá trị người dùng nhập chỉ đưa vào query qua serializer, không nối chuỗi.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | `top=101`, `sortBy` lạ: 400 | Unit |
| AC2 | Admin Site: cả 3 API chỉ có dữ liệu Site mình, kể cả `recentErrors` | Unit/Tay |
| AC3 | Hai Site trùng `UserId` hiện thành 2 dòng ở `usage` | Tay |
| AC4 | `recentErrors` chỉ gồm status ≥ 500, không có body, header | Tay |
| AC5 | `route` chứa ký tự JSON/wildcard không làm đổi câu truy vấn | Unit |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
