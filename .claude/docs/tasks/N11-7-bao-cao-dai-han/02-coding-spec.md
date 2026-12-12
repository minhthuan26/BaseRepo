# N11-7 — Báo cáo dài hạn từ SQL · Coding Spec

- **Trạng thái duyệt:** ✅ đã duyệt bởi Minh Thuận ngày 2026-12-13
- **Yêu cầu:** R16, R29 · **Phụ thuộc:** N11-5, N11-6

## 1. Phạm vi
4 API báo cáo nhận khoảng tới 366 ngày; khoảng vượt 30 ngày gần nhất đọc theo ngày từ SQL, ngày chưa ghi lấy từ Elasticsearch.

## 2. Ngoài phạm vi
- Số liệu theo giờ và danh sách request lỗi của dữ liệu cũ.

## 2b. Phân tích ảnh hưởng (không dùng CodeGraph)
| Đối tượng đổi | Bị ảnh hưởng | Cần cập nhật? |
|---|---|---|
| Kiểm tra khoảng thời gian (N11-4) | 4 API báo cáo | Nâng tối đa lên 366 ngày |
| Output báo cáo | FE | Thêm `p95IsDailyMax`, `missingDates` |

## 3. File được phép tạo/sửa
| Đường dẫn | Tạo/Sửa | Nội dung |
|---|---|---|
| `Base/Analyzer/Analyzer.Contract/DTOs/ReportDTO.cs` | Sửa | 2 field mới |
| `Base/Analyzer/Analyzer.Application/Interfaces/IStatisticRepository.cs` | Sửa | Method đọc |
| `Base/Analyzer/Analyzer.Application/Features/Report/*/*Handler.cs` | Sửa | Chọn nguồn và gộp |
| `Base/Analyzer/Analyzer.Application/Features/Report/ReportMerger.cs` | Tạo | Quy tắc gộp |
| `Base/Analyzer/Analyzer.Infrastructure/Repositories/StatisticRepository.cs` | Sửa | Query đọc, tham số hoá |
| `Base/Analyzer/Analyzer.Api/Controllers/ReportController.cs` | Sửa | Giới hạn mới |

## 4. Thay đổi cơ sở dữ liệu
Không (index thêm nếu cần thì bằng script mới).

## 5. API / giao diện
Đường dẫn không đổi. `interval=hour` với khoảng dài: 400. `missingDates` là các ngày không có ở cả hai nguồn hoặc đã đánh dấu mất.

## 6. Tên theo convention
`ReportMerger`.

## 7. Luồng xử lý
1. Khoảng nằm trọn trong 30 ngày → như cũ.
2. Ngược lại: làm tròn theo ngày (UTC+7); ngày có trong `tbl_Stat_Day` đọc SQL, ngày còn lại trong 30 ngày đọc Elasticsearch.
3. Gộp: cộng số đếm; trung bình = tổng ms / tổng request; p95 = **lớn nhất của p95 từng ngày**, `p95IsDailyMax = true`; xu hướng giữ p95 từng ngày.
4. Phạm vi Site lọc theo cột `SiteId`, cùng quy tắc quyền. `recentErrors` chỉ lấy phần còn trong Elasticsearch.

## 8. Tiêu chí nghiệm thu
| # | Tiêu chí | Loại test |
|---|---|---|
| AC1 | Khoảng 90 ngày trả số liệu cả phần đã bị Elasticsearch xoá | Tay 🔑 |
| AC2 | Ngày vừa có ở SQL vừa còn ở Elasticsearch chỉ tính một lần | Unit |
| AC3 | Trung bình 2 ngày (1 req 100ms, 9 req 200ms) = 190ms; p95 = lớn nhất | Unit |
| AC4 | Admin Site khoảng dài chỉ thấy Site mình | Tay |
| AC5 | 367 ngày: 400; `interval=hour` khoảng dài: 400 | Unit |

## 9. Lệnh kiểm tra
- Build: `dotnet build BaseRepo.slnx` · Test: `dotnet test BaseRepo.slnx`
