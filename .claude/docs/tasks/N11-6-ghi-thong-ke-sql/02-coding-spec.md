# N11-6 — Ghi thống kê theo ngày vào SQL Server · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R21–R28, R30 · **Phụ thuộc:** N11-4 · dùng migration N7 nếu đã có

## 1. Phạm vi
Job chạy theo chu kỳ và API chạy tay: tổng hợp số liệu theo ngày từ Elasticsearch, ghi vào DB `Analyzer`, lưu lịch sử chạy.

## 2. Ngoài phạm vi
- Đọc báo cáo từ SQL (N11-7), tự xoá số liệu, đổi chu kỳ qua API, chạy nhiều instance.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
Chỉ thêm trong service `Analyzer`.

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Analyzer/Analyzer.Api/SQL/BaseAnalyzer.sql` | Tạo | 4 bảng (hoặc `Migrations/V001__statistic.sql` nếu N7 đã xong) |
| `Base/Analyzer/Analyzer.Api/Analyzer.Api.csproj` | Sửa | `Content Include="SQL\**"` |
| `Base/Analyzer/Analyzer.Api/Controllers/StatisticController.cs` | Tạo | `run`, `history` |
| `Base/Analyzer/Analyzer.Api/BackgroundServices/StatisticHostedService.cs` | Tạo | Lịch chạy |
| `Base/Analyzer/Analyzer.Api/appsettings.json` | Sửa | `Statistic`: `IntervalDays` (7), `RunAt` (01:00), `TimeZoneOffsetHours` (7) |
| `Base/Analyzer/Analyzer.Contract/DTOs/StatisticDTO.cs` | Tạo | Input, Filter, Output |
| `Base/Analyzer/Analyzer.Domain/Entities/{ApiDailyStat,UserDailyStat,StatDay,StatRun}.cs` | Tạo | Entity |
| `Base/Analyzer/Analyzer.Application/{Interfaces/IStatisticRepository.cs,Features/Statistic/{RunStatistic,GetStatisticHistory}/*,Mappings/AnalyzerMapping.cs,Options/StatisticOptions.cs}` | Tạo/Sửa | CQRS |
| `Base/Analyzer/Analyzer.Infrastructure/{Repositories/StatisticRepository.cs,DependencyInjection.cs}` | Tạo/Sửa | Dapper + aggregation |

## 4. Thay đổi cơ sở dữ liệu
DB mới `Analyzer`, mọi bảng có `AutoId` và cột audit chuẩn.

| Bảng | Cột chính | Unique |
|---|---|---|
| `tbl_Api_Daily_Stat` | `StatDate`, `Service`, `Method`, `Route`, `SiteId` (`''` nếu anonymous), `IsProxied`, `RequestCount`, `TotalMs`, `MaxMs`, `P50Ms`, `P95Ms`, `Count4xx`, `Count5xx` | 5 cột đầu + `IsProxied` |
| `tbl_User_Daily_Stat` | `StatDate`, `SiteId`, `UserId`, `RequestCount`, `Count4xx`, `Count5xx` | 3 cột đầu |
| `tbl_Stat_Day` | `StatDate`, `CapturedDate`, `IsLost` | `StatDate` |
| `tbl_Stat_Run` | `TriggerType`, `RunBy`, `FromDate`, `ToDate`, `RunStatus`, `RowCount`, `Message`, `StartedDate`, `FinishedDate` | — |

## 5. API / giao diện
| Phương thức | Đường dẫn (qua Gateway) | Đầu vào | Đầu ra | Lỗi |
|---|---|---|---|---|
| POST | `/api/analyzer/statistic/run` | `fromDate`, `toDate` | `runId`, `runStatus`, `rowCount` | 400 (hôm nay, tương lai, quá 30 ngày), 403, 409, 503 |
| GET | `/api/analyzer/statistic/history` | `BaseFilterDTO` | Danh sách lần chạy | 403 |

Cả hai chỉ cho quản trị hệ thống.

## 6. Tên theo convention
`StatisticController`, `RunStatisticCommand`, `GetStatisticHistoryQuery`, `IStatisticRepository`, `StatisticHostedService`.

## 7. Luồng xử lý
1. Job: `IntervalDays` = 0 thì không chạy; ngoài 0–14 thì service không khởi động. Đến hạn (tính từ lần tự động thành công gần nhất, lúc `RunAt`) → chạy. Khi khởi động mà đã quá hạn thì chạy ngay.
2. Ngày cần xử lý: chạy tự động lấy mọi ngày đã kết thúc trong 30 ngày chưa có trong `tbl_Stat_Day`; chạy tay lấy đúng khoảng yêu cầu. Ngày chưa ghi đã quá 30 ngày → `IsLost = 1`.
3. Khoá trong tiến trình (1 instance); đang chạy → 409. Dòng `Running` còn sót khi khởi động được đổi thành `Failed`.
Số liệu theo user bỏ các dòng `IsProxied = true`.
4. Mỗi ngày: đọc hết bằng `composite` aggregation (phân trang `after_key`); trong **một transaction** xoá số liệu ngày đó, chèn mới, ghi `tbl_Stat_Day`.
5. Elasticsearch không có document cho ngày đó mà SQL đã có số liệu → giữ nguyên.
6. Ghi `tbl_Stat_Run` cả khi lỗi; một ngày lỗi thì dừng, các ngày đã ghi giữ lại.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Chạy tay 2 lần cùng khoảng: số dòng và giá trị không đổi | Tay 🔑 |
| AC2 | Tổng `RequestCount` trong SQL bằng số document Elasticsearch của ngày đó | Tay 🔑 |
| AC3 | Ngày không còn index: số cũ trong SQL giữ nguyên | Unit |
| AC4 | Tắt service 3 ngày, chạy lại: tự ghi đủ ngày thiếu | Unit/Tay |
| AC5 | Chạy đồng thời: lần 2 nhận 409 | Tay |
| AC6 | Ranh giới ngày theo UTC+7 (request lúc 23:30 và 00:30 rơi đúng ngày) | Unit |
| AC7 | `IntervalDays` = 3, 7, 0 đúng hành vi; 15 không khởi động | Unit |
| AC8 | Admin Site gọi 2 API: 403 | Tay |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
