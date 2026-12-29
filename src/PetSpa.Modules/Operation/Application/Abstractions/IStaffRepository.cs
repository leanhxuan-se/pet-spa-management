// Khai báo các thao tác truy vấn và ghi dữ liệu nhân viên mà tầng nghiệp vụ sử dụng.
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Application.Abstractions;

internal interface IStaffRepository
{
    // Mở giao dịch ghi cho hồ sơ nhân viên.
    Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct);
    // Khóa hàng nhân viên rồi mới đọc (D-28), giữ khóa đến khi giao dịch kết thúc.
    Task<StaffResponse?> GetForUpdateAsync(long id, CancellationToken ct);
    // Đếm phân công còn hiệu lực trên phiên chưa xong, và ca đang làm hoặc đã lên lịch từ `today` trở đi.
    Task<(int Assignments, int Shifts)> CountPendingWorkAsync(long staffId, DateOnly today, CancellationToken ct);
    // Đọc danh sách nhân viên.
    Task<List<StaffResponse>> GetPageAsync(PageWindow window, CancellationToken ct);
    // Đọc nhân viên theo mã và trả kết quả tìm thấy.
    Task<StaffResponse?> GetByIdAsync(long id, CancellationToken ct);
    // Tạo và lưu nhân viên.
    Task<StaffResponse> CreateAsync(CreateStaffRequest request, CancellationToken ct);
    // Cập nhật dữ liệu được gửi cho nhân viên.
    Task<StaffResponse?> UpdateAsync(long id, UpdateStaffRequest request, CancellationToken ct);
    // Yêu cầu chuyển sang không hoạt động cho nhân viên.
    Task<StaffResponse?> DeleteAsync(long id, CancellationToken ct);
    // Đọc nhân viên rảnh hoặc bận theo thời gian được yêu cầu.
    Task<List<StaffResponse>> GetAvailabilityAsync(DateTime startUtc, DateTime? endUtc, bool available, CancellationToken ct);
}
