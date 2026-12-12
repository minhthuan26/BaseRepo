# N11-4 — Service Analyzer và báo cáo tổng quan · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R10–R12, R16 (30 ngày), R17–R19 · **Phụ thuộc:** N11-2, N11-3, N8-1, N8-3, N8-6

## 1. Phạm vi
Service `Base/Analyzer` (port 8005, 5 layer, DB `Analyzer`), route qua Gateway, phân quyền xem, API tổng quan đọc từ Elasticsearch.

## 2. Ngoài phạm vi
- Top API, xu hướng, theo Site/user (N11-5); ghi SQL (N11-6); khoảng quá 30 ngày (N11-7).

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Route Gateway mới | Danh sách trắng route swagger của N8-1 | Có |
| Cache miss quyền ở `AuthorizationMiddleware` | DB `Analyzer` không có `tbl_User_Role` | Dùng API nội bộ của N8-3, không query DB |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Analyzer/Analyzer.{Api,Application,Contract,Domain,Infrastructure}/*.csproj` | Tạo | 5 project |
| `Base/Analyzer/Analyzer.Api/{Program.cs,appsettings.json,appsettings.Serilog.json,log4net.config,Properties/launchSettings.json,Utils/AddRequiredHeaderParameter.cs}` | Tạo | Theo khuôn Site; `SystemAdmins`, `Elasticsearch:Url`, `ApiMetrics` |
| `Base/Analyzer/Analyzer.Api/Controllers/ReportController.cs` | Tạo | `overview` |
| `Base/Analyzer/Analyzer.Contract/DTOs/ReportDTO.cs` | Tạo | Filter và Output |
| `Base/Analyzer/Analyzer.Application/{Interfaces/IReportRepository.cs,Mappings/AnalyzerMapping.cs,Features/Report/GetOverview/*}` | Tạo | Query + handler |
| `Base/Analyzer/Analyzer.Infrastructure/{DBContext/AnalyzerDbContext.cs,DependencyInjection.cs,Repositories/ReportRepository.cs,Elastic/{ElasticClient.cs,ElasticOptions.cs}}` | Tạo | Truy vấn bằng `HttpClient` |
| `BaseRepo.slnx` | Sửa | 5 project |
| `Base/Gateway/Gateway.Api/{appsettings.json,Program.cs,Utils/RequireAuthProxyConfigFilter.cs}` | Sửa | Cluster 8005, route `/api/analyzer`, swagger |

## 4. Thay đổi cơ sở dữ liệu
Không tạo bảng ở task này. Mật khẩu DB mã hoá theo `ApplicationName`/`ApplicationId` của service; tài khoản Elasticsearch đọc từ biến môi trường `ANALYZER_ES_USERNAME`, `ANALYZER_ES_PASSWORD`.

## 5. API / giao diện
| Phương thức | Đường dẫn (qua Gateway) | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| GET | `/api/analyzer/report/overview` | `from`, `to`, `siteId?` | Mỗi service: `requestCount`, `avgMs`, `p95Ms`, `count4xx`, `count5xx`, `errorRate`; và `total` lấy theo Gateway | 400, 401, 403, 503 |

## 6. Tên theo convention
`ReportController`, `GetOverviewQuery`, `IReportRepository`, `ReportFilterDTO`, `OverviewOutputDTO`, `AnalyzerDbContext`, mã lỗi `[Report_Repo_GetOverview-NN]`.

## 7. Luồng xử lý
1. Controller (`UserOrAdminPolicy`) xác định phạm vi: `IsSystemAdmin()` → toàn bộ, `siteId` tuỳ chọn; `IsSiteAdmin(CurrentSiteId)` → ép `siteId` = Site của mình; còn lại 403.
2. Kiểm khoảng thời gian: mặc định 24 giờ, `from` ≤ `to`, tối đa 30 ngày (N11-7 nâng lên 366).
3. Repository aggregate `terms(Service)` + `avg`, `percentiles(95)`, `filter` 4xx/5xx.
4. Elasticsearch lỗi hoặc timeout (10 giây) → `AppException` 503, không lộ địa chỉ và tài khoản.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | System admin thấy mọi service; `total` bằng số liệu Gateway, không phải tổng cộng dồn | Unit/Tay |
| AC2 | Admin Site truyền `siteId` của Site khác vẫn chỉ nhận số liệu Site mình | Unit |
| AC3 | User thường nhận 403; không token 401 | Tay |
| AC4 | Tắt Elasticsearch: API trả 503, các service khác vẫn chạy | Tay |
| AC5 | Không có dữ liệu: 200, danh sách rỗng | Tay |
| AC6 | `from` > `to`, khoảng > 30 ngày: 400 | Unit |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
