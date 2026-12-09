// Khai báo các thao tác truy vấn và ghi dữ liệu nhân viên mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Application.Abstractions
{
    internal interface IStaffRepository
    {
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
}
